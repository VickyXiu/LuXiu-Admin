---
title: 身份、组织与租户：多租户、组织架构、用户/岗位/角色与菜单权限矩阵
module: modules.iam-tenant
scope: fullstack
code_paths:
  - server/src/LuXiu.Core/Modules/Tenancy/
  - server/src/LuXiu.Core/Modules/Organization/
  - server/src/LuXiu.Core/SeedData/MenuSeed.cs
  - server/src/LuXiu.Core/SeedData/ModuleMenuSeed.cs
  - server/src/LuXiu.Core/SeedData/TenantSnapshot.cs
  - web/src/modules/directory/
  - web/src/modules/identity/
  - web/src/modules/settings/AuthProvidersPage.vue
updated: 2026-12-30
---

# 身份、组织与租户：多租户、组织架构、用户/岗位/角色与菜单权限矩阵

**一句话结论**：租户是隔离与授权的根（共享库 / 独立库 + 套餐功能上界），组织树、岗位、角色、账号构成企业骨架，权限通过「菜单节点携带权限码 → 角色授权 → 按动作叠加数据范围」落到每一次接口调用与行级校验。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 租户与套餐 | `server/src/LuXiu.Core/Modules/Tenancy/Api/{TenantsController,TenantPackagesController,SignedTenantsController,SignedTenantPackagesController}.cs`、`Services/{TenantService,TenantFeatures,TenantExpiry,ExpiryReminders}.cs`、`Domain/{TenantRules,FeaturePolicy,ExpiryCalendar,ProviderConfig}.cs`、`Entity/{Tenant,TenantPackage,TenantFeatureGrant,TenantFeatureGrantHistory,ExpiryPlan}.cs`（`ExpiryDelivery` 也定义在 `ExpiryPlan.cs`） |
| 开户快照 | `server/src/LuXiu.Core/SeedData/TenantSnapshot.cs`、`SeedData/PlatformSeed.cs`、`Modules/Tenancy/Services/TenantService.cs` |
| 认证与账号 | `server/src/LuXiu.Core/Modules/Tenancy/Api/{AuthController,ExternalAuthController,AuthProvidersController,ProfilesController,PreferencesController,EmployeeAccountController,SiteSettingsController}.cs`、`Services/{AuthService,AuthProviders,ExternalAccounts,AccountLinks,LdapAuthenticator,OAuthProviderClient,Profiles}.cs`、`Entity/{AuthProvider,UserIdentity}.cs` |
| 组织与账号 | `server/src/LuXiu.Core/Modules/Organization/Api/{OrganizationsController,RbacController,RoleMembersController,ImportsController,SignedOrganizationsController,SignedRbacController}.cs`、`Services/{Organizations,Users,Roles,RoleMembers,AccountLocks,OrganizationImports,ImportCache}.cs`、`Domain/{OrganizationRules,LoginPolicy}.cs`、`Enum/{DataScopeEnum,GenderEnum}.cs` |
| 菜单与权限矩阵 | `server/src/LuXiu.Core/SeedData/{ModuleMenuSeed,MenuSeed}.cs`、`Modules/Configuration/Api/MenusController.cs`、`Modules/Configuration/Services/Menus.cs`、`Modules/Configuration/Entity/Menu.cs`、`Infrastructure/Access.cs` |
| 前端统一目录 | `web/src/modules/directory/{DirectoryPage,RecordEditor,RecordEditorGroups,RecordDetails,MenuChoices,PermissionScopes,RoleMembers,EmployeeActions,EmployeeSessions,FeatureGrants,ImportCsvDialog,TreeTitle,MenuTypeBadge,EmbeddedMenu,useMenuRows,resources}.ts/vue` |
| 前端身份 | `web/src/modules/identity/{pages/AccountLoginPage,pages/EmailLinkPage,pages/OAuthCallback,pages/ProfilePage,components/*,oauth,brand}.ts/vue`、`stores/sessionStore.ts`、`routes.ts`；`web/src/layout/TenantSwitcher.vue`；`web/src/modules/settings/AuthProvidersPage.vue` |

## 2. 多租户生命周期

### 2.1 租户模型（`sys_tenant`）

| 字段 | 说明 |
| --- | --- |
| `code` / `name` / `host` | 业务编码（唯一）、名称、绑定域名（登录按域名匹配） |
| `tenant_type` | `1` 共享库（主库 + `tenant_id` 过滤）、`2` 独立库 |
| `db_type` / `config_id` / `connection` / `slave_connections` | 独立库类型（0 MySQL / 1 SQL Server / 2 SQLite / 3 Oracle / 4 PostgreSQL）、配置标识、加密主从连接（回读为 `******`） |
| `status` / `expire_time` / `expiry_updated_at` / `expired_at` | 状态、到期时间、到期时间最近修改时间、已完成到期结算的截止时间 |
| `admin_user_id` | 租户管理员账号 |
| `logo` / `title` / `vice_title` / `watermark` / `copyright` / `icp` / `login_background` | 品牌与登录页 |
| `language_codes` | 企业启用语种（空表示继承平台） |
| `session_stamp` | 会话失效标记（停用/过期后使旧会话失效） |

### 2.2 开户流程（`TenantsController` + `TenantService` + `TenantSnapshot`）

```mermaid
sequenceDiagram
  participant P as 平台管理员
  participant TC as TenantsController
  participant TS as TenantService
  participant SN as TenantSnapshot
  participant FS as TenantFeatures
  P->>TC: POST /api/v1/tenants（tenantType, status, adminAccount, adminRealName, 套餐或 grantedMenuIds, 独立库另填 dbType/configId/connection）
  TC->>TS: 创建租户（根组织类型与排序取平台参数 org.root_type / org.root_sort_no）
  TS->>SN: Create(root, admin, modules)
  SN->>SN: SyncMenus（按 FeaturePolicy.Limit 复制授权菜单）
  SN->>SN: Copy 字典类型/字典项/参数/语种/词条包/字段译文
  SN->>SN: 复制本地存储配置、开放接口默认值与租户端点策略、归档策略、定时任务（排除 tenant_expiry / log_replay / notice_presence）
  SN->>SN: 各 IModuleSeed.CopyTo（符合条件的报表数据集、通知模板，不复制通知规则）
  TS-->>P: 201 + 租户（自动生成初始密码时仅返回一次 initialPassword）
```

关键规则（实查）：
- 敏感参数开户时清空（`IsSecret`、`mail.capture_folder`、`web.public_origin`、`notification.allowed_webhook_origins`），`mail.mode` 固定 `CAPTURE`，`captcha.mode=TURNSTILE` 回退为内置初值；区划**不**复制（新租户 `sys_region` 为空）。
- 复制时为每条记录重新分配雪花 ID 并映射父级/引用（`ids` 映射表），`Version` 归零并重新盖审计主体。
- 菜单同步（`SyncMenus`）：按编码补入缺项或翻转 `Revoked`，保留本地改名、排序与非内置菜单；共享库与独立库分别使用各自事务。
- 开户只复制未配置授权的[报表数据集](reporting-and-datasets.md)。`ReportDatasetSeed.CopyTo` 在副本上修正与原始种子完全一致的列清单，去掉裸主键 `id`，保留 `orgId`、自定义列及列序。
- `Bootstrap` 对启用的独立库企业单独检查结构（账本 `TENANT`）。允许补种时，启用的共享库与独立库企业依次执行 `MenuSeed.Apply`、`ParameterSeed.Apply`、`LanguageSeed.Apply`、`DictionarySeed.Apply`、`ScheduledTaskSeed.EnsureApproval` 和各模块的 `IModuleSeed.UpgradeTenant`。报表模块只修正已有内置数据集的原始列，不补回已删除或未复制的数据集，不改变授权。另见[内置字典与语言包升级](system-config.md)。
- 套餐（`sys_tenant_package`）保存菜单快照，**修改套餐后须显式执行同步**（`POST /api/v1/tenant-packages/{id}/sync`）才会重写绑定租户的功能授权；`PUT /api/v1/tenants/{id}/feature-grants` 可单独调整并留下 `sys_tenant_feature_grant_history`（含 `preview` 预检接口）。

### 2.3 到期与提醒

| 规则 | 实现 |
| --- | --- |
| 剩余天数 | `ExpiryCalendar` 按上海日历日差计算；`0–7` 日与 `0–30` 日均含边界，负值为已过期 |
| 登录有效性 | 按实际截止时刻检查（不是日历日） |
| 提醒 | `ExpiryReminders`（`GET /api/v1/expiry-reminders`、`PUT /api/v1/expiry-reminders`、`GET /api/v1/expiry-reminders/deliveries`）；参数 `tenant.expiry_reminder_days`（初值 `7,1`）、`tenant.expiry_reminder_channel`（`IN_APP`/`EMAIL`/`BOTH`） |
| 指定租户续期 | `PUT /api/v1/tenants/{id}/expire-time`，携带 `expireTime` 和 `version`，需 `platform.tenants.manage` |
| 指定租户提醒 | `GET /api/v1/tenants/{id}/expiry-plan`、`GET /api/v1/tenants/{id}/expiry-deliveries` 需 `platform.tenants.view` 或 `platform.tenants.manage`。`PUT /api/v1/tenants/{id}/expiry-plan` 仅管理权限。`ExpiryReminders` 仅在实际入队成功后写 `QueuedAt` |
| 到期投递名称 | `ExpiryDelivery.tenantName` 是到期企业的当前名称。`ExpiryReminders.Deliveries` 先过滤分页，再按当页 `tenantId` 批量查名。该字段只读、不入库，企业已删除时可为空。 指定租户查询按 `TenantId` 过滤，提醒设置页按当前接收域过滤，企业接收域还要求到期企业为本企业。`HistoryDialog.vue` 缺名显示 `—` |
| 授权历史 | `GET /api/v1/tenants/{id}/feature-grants/history/{historyId}` 需 `platform.tenants.view` 或 `platform.tenants.manage`，同时匹配租户和历史记录主键。未匹配返回 404。`FeatureGrants.vue` 显示操作人名称，名称缺失显示 `—` |
| 调度 | 任务 `tenant_expiry`（`Tenants:TickMs`，默认 60000ms）仅在平台库执行 |

## 3. 组织、岗位、账号

### 3.1 组织（`sys_org`）

| 规则 | 说明 |
| --- | --- |
| 必填 | `parentId`（根组织传 0）、`orgType`、`sortNo`、`status` |
| 类型字典 | `org_type`：`101` 集团、`201` 公司、`301` 部门、`401` 区域、`501` 组 |
| 根组织保护 | 根组织不可停用、删除或合并（`ORG_ROOT_PROTECTED`） |
| 停用前置检查 | 参数 `org.dept_disable_members`、`org.dept_disable_children`（初值 1）控制是否检查启用账号与启用下级 |
| 合并 | `POST /api/v1/orgs/{id}/merge`（`dept.manage`）；历史资源归属由 `org.merge_asset_owner`（KEEP/MOVE，初值 MOVE）、公告受众由 `org.merge_notice_audience`（KEEP/MOVE，初值 KEEP）决定 |
| 调岗 | `POST /api/v1/users/transfer`（`user.manage`）；目标范围 `org.transfer_target_scope`（TENANT_ENABLED/OPERATION_SCOPE）、资源归属 `org.transfer_asset_owner`（KEEP/MOVE，初值 KEEP） |
| 树查询 | `GET /api/v1/orgs/tree` 供组织/账号/角色页面共用（`dept.view`/`dept.manage`/`user.view`/`user.manage`/`role.manage` 任一） |

### 3.2 岗位（`sys_pos`）

- 必填 `sortNo`、`status`；`GET /api/v1/positions/options` 供账号页选择；账号支持主岗 + 兼岗（`sys_user_position`），**清空主岗后兼岗不会自动升为主岗**。

### 3.3 账号（`sys_user`）

| 规则 | 说明 |
| --- | --- |
| 必填 | `employeeStatus`（`ACTIVE`/`PROBATION`/`RESIGNED`）、`employmentType`（`FULL_TIME`/`INTERN`/`CONTRACTOR`）、`status`；主岗位为必填业务字段 |
| 扩展字段 | `jobNum`（工号）、`managerUserId`、`joinDate`、`sortNo`、`remark`（迁移 `20261222_001`） |
| 账号类型 | `AccountType`：`999` 平台超管、`888` 租户管理员（`Access.Admin`） |
| 细粒度权限 | `user.view` / `user.manage` / `user.assign`（分配角色）/ `user.reset_password` / `user.unlock` / `user.sessions`（会话管理） |
| 会话列表 | 均需 `user.sessions`。`GET /api/v1/users/{id}/sessions` 可查本人，查其他账号须 `auth.session_admin=BOTH` 并在可见范围内。`GET /api/v1/users/sessions` 按组织查询也要求 `BOTH`。`isCurrent` 标识当前连接 |
| 下线范围 | `DELETE /api/v1/users/{id}/sessions/{sid}` 仅下线指定终端，需 `BOTH`。`DELETE /api/v1/users/{id}/sessions` 省略 `sid` 会下线目标账号所有终端，允许 `ALL` 或 `BOTH`。`SELF` 禁止管理端下线，两种操作都不能下线本人。非管理员仅可操作范围内的普通账号，指定会话不存在返回 404 |
| 锁定 | `login.maxAttempts`（5）、`login.lockMinutes`（15）；`AccountLocks` + `ILockNotification` 按已配置规则通知管理员；`GET /api/v1/users/lock-history` |
| 密码 | 最小长度 `password.minLength`（8–128）；一次性口令 `auth.temporary_minutes`（30）；强度分 `auth.minimum_score`（0–4，默认 3）、`auth.check_score_on_login`；创建/重置仅一次返回初始密码，首次登录强制改密 |
| 头像 | PNG/JPEG/WebP，最大 2 MiB（`POST /api/v1/users/{id}/avatar`、`DELETE /api/v1/users/{id}/avatar`、`/api/v1/account/avatar`） |
| 脱敏 | 本人资料显示真实手机号；列表与登录信息使用掩码 |
| 导入 | 见 [接口契约与错误体系](../foundation/api-and-errors.md) 的组织导入章节 |

### 3.4 角色与数据范围（`sys_role` / `sys_role_menu` / `sys_role_org`）

| 规则 | 说明 |
| --- | --- |
| 角色字段 | `code`、`name`、`dataScope`、`sortNo`、`status`、`remark`、`menuIds`、`permissionCodes`、`permissionScopes`（按权限码的 `DataScope` + `CustomOrgIds`） |
| 数据范围 | `1` 全部数据、`2` 本组织及以下、`3` 仅本组织、`4` 仅本人、`5` 自定义组织（字典 `data_scope`） |
| 授权校验 | `Roles.ValidateRole`：非管理员只能授予自身已有权限与可见部门范围；`dataScope=5` 的自定义组织必须存在且启用；不能编辑自己所属角色（`ROLE_SELF_EDIT_FORBIDDEN`）；有成员的角色不可删除（`ROLE_IN_USE`）；停用角色不可分配（`ROLE_DISABLED`） |
| 成员管理 | `GET /api/v1/roles/{id}/users`、`POST /api/v1/roles/{id}/users`、`DELETE /api/v1/roles/{id}/users`、`GET /api/v1/roles/{id}/candidate-users`（`role.manage`） |
| 生效计算 | 见 [系统总体架构](../foundation/architecture.md) 的 RBAC 与数据权限链路 |

## 4. 菜单权限矩阵

### 4.1 菜单模型（`sys_menu`）

| 字段 | 说明 |
| --- | --- |
| `code` / `parent_id` / `sort_no` | 编码（租户内唯一）、上级、排序 |
| `scope` | `PLATFORM`（仅平台）或 `COMMON`（平台与企业共用） |
| `menu_type` | `GROUP`（分组）、`ROUTE`（页面）、`BUTTON`（按钮权限）；前端类型还支持 `EXTERNAL`（外链）与 `REPORT`（报表） |
| `permission_code` | 关联权限码（按钮与页面均可携带） |
| `route_path` / `component` / `url` / `open_mode` / `report_id` | 路由、组件、外链、打开方式、关联报表 |
| `title` / `title_key` / `icon` | 标题、本地化键、图标 |
| `visible` / `status` / `built_in` / `revoked` | 显隐、启停、是否内置、套餐是否已撤销 |
| `keep_alive` / `affix_tab` | 切换页签是否缓存、是否常驻页签（`home` 内置为 true） |

### 4.2 内置根分组与模块（`ModuleMenuSeed` 实查 10 组）

| 根菜单 | 作用域 | 页面 |
| --- | --- | --- |
| 平台运营 | PLATFORM | 租户管理、租户套餐 |
| 组织与权限 | COMMON | 组织架构、岗位管理、角色管理、账号管理 |
| 系统配置 | COMMON | 菜单管理、字典管理、多语言管理、翻译词条、参数配置、品牌设置、行政区划、认证集成 |
| 文件与存储 | COMMON | 对象存储、文件资料 |
| 审计与运维 | COMMON | 审计日志、运行日志、运维监控、定时任务、在线用户、缓存监控、接口文档 |
| 开放接口 | COMMON | 开放应用、开放 API 调用记录 |
| 开发工具 | COMMON | 代码生成器、表单构建器、图标库 |
| 协作办理 | COMMON | 公告管理、站内消息中心、通知规则 |
| 报表与打印 | COMMON | 数据集目录、统计报表、打印模板 |
| OA 审批 | COMMON | 发起申请、我的申请、审批中心、流程管理 |

平台的 `MenuSeed.Apply` 按固定清单补齐页面与按钮节点（含 `dept/position/role/user` 的 `.view`/`.manage`、`user.assign`/`user.reset_password`/`user.unlock`/`user.sessions`、`oa.*` 17 个权限码、`notice.*` 7 个、`file.*` 8 个、`print/report/openapi` 的 `.view`/`.manage`、`audit.ip`、`ops.manage`、`settings.manage`、`platform.*` 等）；控制器侧实际使用 65 个不同权限码（`RequirePermission` 去重）。

平台新库的 40 个内置路由均有图标。[MenuSeed.CoreRouteIcons](../../server/src/LuXiu.Core/SeedData/MenuSeed.cs) 为以下 12 个路由指定图标。

| 存量修复条件 | 菜单编码与图标 |
| --- | --- |
| 图标为空或空白 | `home` → `House`、`tenants` → `OfficeBuilding`、`menus` → `Menu`、`dept` → `TreeSquareDot`、`position` → `Briefcase`、`role` → `UserSafety`、`user` → `Usergroup`、`dict` → `Notebook`、`account` → `User` |
| 图标为空、空白或原值 `Document` | `lang-texts` → `Translate`、`audit-logs` → `FileSafety`、`runtime-logs` → `SystemLog` |

新企业由 `TenantSnapshot.SyncMenus` 按授权复制平台可用的公共菜单及图标。启动补种时，平台和已启用的共享库、独立库企业由 `UpgradeIcons` 按租户、菜单 ID、编码及原图标复核后只改 `Icon`。不覆盖其他自定义图标，不改变撤销状态，不为企业补建未授权菜单。非内置和已删除记录不参与。重复启动无匹配项时不写菜单表，见[图标回归测试](../../server/tests/LuXiu.Tests/MenuIconTests.cs)。

### 4.3 菜单接口

| 接口 | 权限 |
| --- | --- |
| `GET /api/v1/menus/my` | 登录即可（返回当前身份可用菜单树，含译文与 `keepAlive`/`affixTab`） |
| `GET /api/v1/roles/grantable-menus` | `role.view` / `role.manage` |
| `GET /api/v1/menus`、`POST /api/v1/menus`、`PUT /api/v1/menus/{id}`、`DELETE /api/v1/menus/{id}` | `menus.manage` |
| `GET /api/v1/open/menus` | 开放应用签名（`menus.read`） |

## 5. 认证集成（外部身份）

| 能力 | 规则 |
| --- | --- |
| 维护入口 | `GET /api/v1/auth-providers`、`POST /api/v1/auth-providers`、`PUT /api/v1/auth-providers/{id}`、`DELETE /api/v1/auth-providers/{id}`、`POST /api/v1/auth-providers/{id}/test`。平台与企业均按 `AuthProviders.Require` 判断，查看需 `settings.view`/`settings.manage`，写入与探活需 `settings.manage`；编辑请求体带 `version`，删除在查询串带 `version` |
| 密钥 | 仅写入，读取返回掩码；更新传空值或 `******` 保留原密钥；更改密钥接收端需重新提交 |
| LDAP | `configJson` 含 `host/port/useSsl/baseDn/bindDn/userFilter/accountAttr/nameAttr/emailAttr`；部署方通过 `Authentication__AllowedLdapServers`（如 `directory.example.org:636`，逗号分隔）白名单放行，未指定时拒绝连接；需能读取稳定 `entryUUID`/`objectGUID`；留空 `bindDn` 表示匿名搜索 |
| OAuth | `authorizeUrl/tokenUrl/userInfoUrl/redirectUri` 均为不带查询串或片段的 HTTPS 地址；通用 OIDC 使用授权码 + PKCE S256 + UserInfo（不使用 ID Token 作为登录凭证）；企业微信提供 `corpId`/`agentId`，钉钉、飞书各用其令牌与用户信息接口 |
| 登录流程 | `GET /api/v1/auth/providers?tenantCode=` → 前端暂存 `state` 与 `providerId` → 回调核对 `state`（5 分钟、单次使用）后提交 `code` + `state`；绑定时 `authorize` 传 `bind=true` 并携带原会话 Bearer |
| 边界 | **账号由管理员预先创建，只有已绑定身份才能通过外部认证登录**；未绑定返回 403 `EXTERNAL_IDENTITY_UNBOUND`，同名账号不自动关联；LDAP 绑定走 `POST /api/v1/account/bindings/ldap`，查询用 `GET /api/v1/account/bindings`，解绑用 `DELETE /api/v1/account/bindings/{id}` |
| 外部姓名 | OAuth 依次检查 `name` 和 `nick`，LDAP 读取 `nameAttr`。`UserIdentity.NameForDisplay` 去除首尾空白后排除空姓名和与 `externalId` 相同的值。无可用姓名时 `ExternalAccounts.Bind` 写入空字符串，OAuth 绑定回调的 `binding.externalName` 与 LDAP 绑定的 `externalName` 均为空字符串 |
| 查询与展示 | `ExternalAuthController.Bindings` 查询本人绑定时再次规范化姓名，已有记录也不会把外部标识当作姓名返回。`AccountBindings.vue` 的 `bindingName` 通过 `relationName` 排除缺名、标识重名和含连续 15 位以上数字的文本，纯数字姓名也显示 `—`，不使用外部账号或标识补位 |

## 6. 前端实现要点

| 能力 | 实现 |
| --- | --- |
| 统一目录页 | `DirectoryPage.vue` + `resources.ts` 用同一套列表/编辑/详情渲染 `tenants`、`tenant-packages`、`menus`、`orgs`、`positions`、`roles`、`users`（以及字典类型/字典项），字段与列由 `resources` 声明 |
| 字段显隐 | `visibleFields`：独立库才显示 `dbType/configId/connection/slaveConnections`；菜单按 `menuType` 显示路由/外链/报表字段；`customOrgIds` 仅 `dataScope=5` 显示 |
| 敏感字段 | `secrets = ['connection','slaveConnections','initialPassword','adminPassword']` 为空时不提交（保留原值） |
| 权限判定 | `writable(session, resource, row, type)`：普通资源看 `resources[resource].manage`；字典按平台/租户与 `ownerScope` 细分；枚举字典不可编辑 |
| 目录详情与编辑 | `RecordDetails.vue` 显示负责人、主管、组织、岗位及角色的可读名称，缺名显示 `—`。`RecordEditor.vue` 已移除旧兼容分支，已选对象不在可选范围时保留禁用项并使用已有名称或 `—`，不回退数字 ID |
| 角色授权 UI | `MenuChoices.vue`（菜单树多选）、`PermissionScopes.vue`（按权限码设置数据范围与自定义部门）、`RoleMembers.vue`（成员增删） |
| 账号 UI | `EmployeeActions.vue`（分配角色/重置密码/解锁）、`EmployeeSessions.vue`（会话下线）、`ImportCsvDialog.vue`（CSV/XLSX 导入） |
| 套餐与授权 | `FeatureGrants.vue`（租户功能授权、预览、历史） 。`DirectoryPage.vue` 传入的租户名称与授权弹窗标题均去除首尾空白，缺名显示 `—`，不回退到租户 ID |
| 授权与会话弹窗 | `FeatureGrants.vue`、`EmployeeSessions.vue`、`RoleMembers.vue` 使用紧凑表格与贴底分页。企业到期筛选取 `tenant_expiry_bucket`，导入模式取 `import_mode`，缺默认值不自动选择 |
| 身份页 | `AccountLoginPage.vue`（域名/租户选择、验证码四模式、外部认证）、`OAuthCallback.vue`、`EmailLinkPage.vue`、`ProfilePage.vue`（资料、头像、语言、绑定、密码） |
| 当前身份与权限 | `sessionStore.allowed(code)` 从 `session.current` 读取权限。未登录或须改密时拒绝具体权限，非平台租户不能使用 `platform.*`。`ProfilePage.vue` 仅在用户无须改密且处于原租户时显示外部账号绑定区。见[当前身份回归测试](../../web/tests/currentIdentity.test.ts) |

## 7. 常见注意事项与 `AGENTS.md` 红线关联

1. **账号只能由管理员人工开户**（二.3）：不得引入外部认证自动开户或自助注册；外部身份与站内账号严格 1:1。
2. **必填字段严格校验**（二.2）：组织 `parentId/orgType/sortNo/status`、岗位排序与状态、账号 `employeeStatus/employmentType/status`、角色 `dataScope`、开户 `tenantType/status/adminAccount/adminRealName` + 套餐或 `grantedMenuIds` 均必填，缺填直接 400。
3. **无代码默认值**（二.2）：根组织类型与排序只能来自平台参数 `org.root_type`、`org.root_sort_no`；前端不得为下拉自动选第一项。
4. **禁止裸露雪花 ID 与内部枚举码**（一.7）：角色/岗位/部门/用户引用一律显示名称（`OaReader.Names`、`OutputLabels`、`DirectoryPage` 的 `leaderName`/`orgName`/`posNames` 列）；状态与类型用字典标签。
5. **授权不得越权**：非管理员只能授予自身权限与可见部门范围；套餐变更需显式同步才生效。
6. **会话与密码安全**：初始密码与临时口令仅返回一次，不得写入日志或文档；管理员不能通过会话入口下线本人。
7. **Git 纪律**（三.4）：未经负责人明确指示，禁止 `git commit` / `git push`。

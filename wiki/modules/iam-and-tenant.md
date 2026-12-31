---
title: 身份、组织与租户：多租户、组织架构、用户/岗位/角色与菜单权限矩阵
module: modules.iam-tenant
scope: fullstack
code_paths:
  - server/src/LuXiu.Core/Modules/Tenancy/
  - server/src/LuXiu.Core/Modules/Organization/
  - server/src/LuXiu.Core/SeedData/MenuSeed.cs
  - server/src/LuXiu.Core/SeedData/ModuleMenuSeed.cs
  - server/src/LuXiu.Core/SqlSugar/Baseline.cs
  - web/src/modules/organization/
  - web/src/modules/tenancy/
  - web/src/modules/configuration/pages/AuthProvidersPage.vue
updated: 2026-12-31
---

# 身份、组织与租户：多租户、组织架构、用户/岗位/角色与菜单权限矩阵

宿主超管管理真实企业和全局菜单。企业账号的有效权限由可用菜单、企业授权、角色及动作数据范围共同决定。登录与切企均保留来源身份，审计可追溯至实际操作人。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 租户与套餐 | `server/src/LuXiu.Core/Modules/Tenancy/Api/{TenantsController,TenantPackagesController,SignedTenantsController,SignedTenantPackagesController}.cs`、`Services/{TenantService,TenantFeatureService,TenantExpiryService,ExpiryReminderService}.cs`、`Domain/{TenantRules,FeaturePolicy,ExpiryCalendar,ProviderConfig}.cs`、`Entity/{Tenant,TenantPackage,TenantFeatureGrant,TenantFeatureGrantHistory,ExpiryPlan}.cs`（`ExpiryDelivery` 也定义在 `ExpiryPlan.cs`） |
| 宿主与开户 | [SystemBranding](../../server/src/LuXiu.Core/Modules/Tenancy/Entity/SystemBranding.cs)、[SystemSeed](../../server/src/LuXiu.Core/SeedData/SystemSeed.cs)、[TenantService](../../server/src/LuXiu.Core/Modules/Tenancy/Services/TenantService.cs)、[TenantFeatureService](../../server/src/LuXiu.Core/Modules/Tenancy/Services/TenantFeatureService.cs) |
| 认证与账号 | `server/src/LuXiu.Core/Modules/Tenancy/Api/{AuthController,ExternalAuthController,AuthProvidersController,ProfilesController,PreferencesController,EmployeeAccountController,SiteSettingsController}.cs`、`Services/{LoginEntryService,AccountDirectoryService,SignInService,TotpService,AuthService,AuthProviderService,ExternalAuthService,AccountLinkService,LdapAuthenticatorService,OAuthProviderService,OidcService,ProfileService,EmployeeSessionService,SiteSettingService,ReminderSettingService}.cs`、`Entity/{AccountDirectory,AuthProvider,UserIdentity}.cs`、`Dto/{AuthDtos,TotpDtos}.cs` |
| 组织与账号 | `server/src/LuXiu.Core/Modules/Organization/Api/{OrganizationsController,RbacController,RoleMembersController,ImportsController,SignedOrganizationsController,SignedRbacController}.cs`、`Services/{OrganizationService,OrganizationDictionaryReferenceService,UserService,UserCredentialService,RoleService,RoleMemberService,AccountLockService,AccountPreferenceService,OrganizationImportService,OrganizationMappingService,ImportCacheService}.cs`、`Domain/{OrganizationRules,LoginPolicy}.cs`、`server/src/LuXiu.Core/Modules/Organization/Enum/{DataScopeEnum,GenderEnum}.cs` |
| 菜单与权限矩阵 | `server/src/LuXiu.Core/SeedData/{ModuleMenuSeed,MenuSeed}.cs`、`Modules/Configuration/Api/MenusController.cs`、`Modules/Configuration/Services/MenuService.cs`、`Modules/Configuration/Entity/Menu.cs`、`Infrastructure/Access.cs` |
| 前端统一目录 | `web/src/modules/organization/pages/DirectoryPage.vue`、`web/src/modules/organization/components/{RecordEditor,RecordEditorGroups,RecordDetails,PermissionScopes,RoleMembers,EmployeeActions,EmployeeSessions,ImportCsvDialog,TreeTitle}.vue`、`web/src/modules/configuration/components/{MenuChoices,MenuTypeBadge}.vue`、`web/src/modules/tenancy/components/FeatureGrants.vue`、`web/src/modules/configuration/pages/EmbeddedMenuPage.vue`、`web/src/modules/configuration/model/menuRows.ts`、`web/src/modules/organization/model/resources.ts` |
| 前端身份 | `web/src/modules/tenancy/pages/{AccountLoginPage,EmailLinkPage,OAuthCallbackPage,ProfilePage}.vue`、`web/src/modules/tenancy/components/`、`web/src/modules/tenancy/api/oauth.ts`、`web/src/modules/tenancy/model/brand.ts`、`web/src/modules/tenancy/composables/sessionStore.ts`、`web/src/router/tenancyRoutes.ts`、`web/src/layout/TenantSwitcher.vue`、`web/src/modules/configuration/pages/AuthProvidersPage.vue` |

## 2. 多租户生命周期

### 2.1 登录域、身份与切换

空库先初始化宿主品牌、根组织和超管，`sys_tenant` 中没有企业记录。`SystemBranding` 实现 `IWorkspace`，工作域 ID 为 0。登录与切换的 ID 均按十进制字符串传输。

| 当前身份 | `tenantId` | `originTenantId` | `isSuperAdmin` | `actingTenant` |
| --- | --- | --- | --- | --- |
| 宿主超管 | `"0"` | `"0"` | true | null |
| 超管切入企业 | 目标企业 ID | `"0"` | true | 目标企业的 `Space` 对象 |
| 企业账号直登 | 企业 ID | 企业 ID | false | null |

1. [AuthController](../../server/src/LuXiu.Core/Modules/Tenancy/Api/AuthController.cs) 的 `GET /api/v1/auth/tenant-branding` 只读取实际请求域名。命中时 `matched=true`，品牌、验证策略和身份候选限于该企业。与域名冲突的企业编码或 ID 返回 `TENANT_HOST_MISMATCH`。未绑定入口展示宿主品牌，首屏不提供企业列表。
2. `POST /api/v1/auth/login` 接收账号或邮箱、密码与挑战结果。未限定工作域时以宿主策略校验挑战，再由[账号目录](../../server/src/LuXiu.Core/Modules/Tenancy/Services/AccountDirectoryService.cs)定位候选，回到归属库校验密码。单一匹配直接继续，多个不同工作域验密成功才返回选企凭证。若同一工作域有多个通过者则拒绝登录。已启用 TOTP 的用户须继续验证动态口令。
3. `GET /api/v1/tenants/switchable` 只列可进入的有效企业。超管向 `POST /api/v1/auth/change-tenant` 提交 `{"tenantId":"企业ID"}` 切入，提交 `{"tenantId":"0"}` 返回。企业普通账号如有显式配置的 `Memberships` 映射，则按 `Access.CanEnter` 和目标成员身份进入获准企业，不能获得超管身份。
4. `TenantSwitcher.vue` 先确认离开，`sessionStore.ts` 安装响应中的新凭据与身份，重载语言、菜单和字典。超管切入后仍为 999，可管理目标数据。`ApiGuard` 以 `CHANGE_TENANT` 记录切换，`operatorId`、`operatorAccount` 取原账号，`targetTenantId` 取目标域。验证见[双主体审计测试](../../server/tests/LuXiu.Tests/SystemIdentityTests.cs)。

[AdminLayout.vue](../../web/src/layout/AdminLayout.vue) 在非受限代管状态下，把 [TenantSwitcher.vue](../../web/src/layout/TenantSwitcher.vue) 从顶栏移到其下方。超管可跨页查看代管横幅。横幅展示超管身份、可用的真实姓名、完整企业名和审计提示，返回操作单独发起切换，手机窄屏允许换行。`isSuperAdmin` 表示身份，`isSystem` 表示所处工作域。代管保留管理权限，个人绑定和 OA 发起等原账号操作仍须满足 `inOriginTenant`。

#### 账号目录与找回密码

主库 [sys_account_directory](../../server/src/LuXiu.Core/Modules/Tenancy/Entity/AccountDirectory.cs) 以 `(tenant_id, user_id)` 唯一，另建账号和邮箱索引。账号、邮箱去首尾空白并转小写，电话只作联系信息。目录不保存口令。`UserService.RoutingAccounts` 只纳入启用账号，宿主仅纳入超管，企业排除超管。候选查询再次检查企业有效性、实际用户和登录标识，不遍历无关独立库。

启用种子写入时，[Bootstrap](../../server/src/LuXiu.Core/Infrastructure/Bootstrap.cs) 对宿主及所有有效共享、独立企业执行 `Reconcile`。日常开户、用户维护、批量导入、停用和重新启用分别由 [Store](../../server/src/LuXiu.Core/SqlSugar/Store.cs) 与 [TenantService](../../server/src/LuXiu.Core/Modules/Tenancy/Services/TenantService.cs) 协调同步。验证见[账号路由测试](../../server/tests/LuXiu.Tests/LoginRoutingTests.cs)。

`POST /api/v1/auth/forgot` 支持只传 `account`，也可传 `tenantId` 收窄匹配范围。绑定域名优先。无匹配、多个企业归属、域名与指定企业冲突或宿主账号均不发信。仅当唯一企业账号有效、已验证邮箱、不是企业指定管理员且 `auth.recovery_mode=EMAIL` 时才尝试发信。匿名响应不披露命中或投递状态。`POST /api/v1/auth/recover` 用单次链接重设密码。

#### 选企、动态口令与会话

[SignInService](../../server/src/LuXiu.Core/Modules/Tenancy/Services/SignInService.cs) 按阶段签发独立的单次凭证，选企和二次验证各有效 120 秒。消费时复核请求 Host、连接地址、User-Agent、用户版本与安全状态。中间状态没有访问令牌，审计标为 `LOGIN_CHALLENGE`。LDAP 及 OAuth 登录同样进入已启用的二次验证，身份绑定回调另行处理。请求字段见[认证契约](../foundation/api-and-errors.md)。

[TotpService](../../server/src/LuXiu.Core/Modules/Tenancy/Services/TotpService.cs) 限本人原登录域操作。个人中心用本地二维码或手工密钥绑定，临时材料绑定会话和用户版本，五分钟有效。启停均须当前密码和六位数字字符串。Otp.NET 校验当前或前一个 30 秒时间步，`UserService.ConsumeTotp` 仅允许时间步向前推进，避免并发重用。`sys_user` 的 `totp_enabled`、`encrypted_totp_secret`、`totp_last_step` 不随用户实体序列化，密钥按租户与用户隔离保护，关闭时清空。详见[动态口令测试](../../server/tests/LuXiu.Tests/TotpTests.cs)。

### 2.2 企业模型（`sys_tenant`）

| 字段 | 说明 |
| --- | --- |
| `code` / `name` / `host` | 业务编码（唯一）、名称、绑定域名（登录按域名匹配） |
| `tenant_type` | `1` 共享库（主库 + `tenant_id` 过滤）、`2` 独立库 |
| `db_type` / `config_id` / `connection` / `slave_connections` | 独立库类型为整数，0 MySQL、1 SQL Server、2 SQLite、3 Oracle、4 PostgreSQL。配置标识唯一，创建后不得更换标识或类型。主从连接加密保存，查询返回 `hasConnection`、`hasSlaveConnections` 和掩码，SQLite 不支持从库 |
| `status` / `expire_time` / `expiry_updated_at` / `expired_at` | 状态、到期时间、到期时间最近修改时间、已完成到期结算的截止时间 |
| `admin_user_id` | 企业专用管理员的用户标识 |
| `logo` / `title` / `vice_title` / `watermark` / `copyright` / `icp` / `login_background` | 品牌与登录页 |
| `language_codes` | 企业允许使用的语种，空表示继承全局配置 |
| `session_stamp` | 会话失效标记（停用/过期后使旧会话失效） |

### 2.3 企业开户与授权

```mermaid
sequenceDiagram
  participant A as 宿主超管
  participant C as TenantsController
  participant S as TenantService
  participant M as 主库
  participant T as 企业数据域
  A->>C: POST /api/v1/tenants
  C->>S: Create（企业信息、管理员、套餐或授权）
  S->>M: 企业记录、功能授权与历史
  opt 独立库
    S->>T: StartupChecks.Prepare（provision 为 true）
  end
  S->>T: 根组织、专用管理员、本地默认存储
  S-->>A: 企业资料，自动生成口令时返回 initialPassword
```

- `system.tenants.manage` 负责开户。企业编码和非空绑定域名须唯一，必须提交管理员账号、姓名及有效套餐或非空菜单授权。独立库创建时获取启动锁并同步业务表。共享库沿用主库事务，独立库在目标库使用本地事务写入开户所需的三行数据。
- [开户表单](../../web/src/modules/organization/components/RecordEditor.vue) 先依次校验基础字段，再校验授权。若未选择套餐，必须至少勾选一个菜单并提交 `grantedMenuIds`。缺少授权时定位到提示本身，过渡完成后只在焦点项受遮挡时调整滚动位置。
- 菜单、字典、参数、语言包、通知规则、通知模板、数据集、开放与归档策略、定时任务定义均不在开户时复制。配置读取、覆盖和恢复见[全局基线](../foundation/backend-and-data.md)。本地文件以 `{tenantId}/` 隔离。
- [TenantFeatureService](../../server/src/LuXiu.Core/Modules/Tenancy/Services/TenantFeatureService.cs) 与 `FeaturePolicy.Normalize` 校验授权并补齐可达祖先。修改套餐后须用 `POST /api/v1/tenant-packages/{id}/sync` 同步到绑定企业。单个企业可用 `POST /api/v1/tenants/{id}/feature-grants/preview` 预检，再通过 `PUT /api/v1/tenants/{id}/feature-grants` 保存。收回项需与 `confirmedRemovedMenuIds` 完全一致，否则返回 `GRANT_REVIEW_REQUIRED`。保存校验版本、记录变更前后菜单和操作人，并失效对应企业缓存。
- 停用或到期会使会话失效。独立库从不可用恢复为可用时再次校验结构。`POST /api/v1/tenants/{id}/reset-admin-password` 仅重置对应企业专用管理员的密码。

| 超管入口 | 方法与路径 | 权限 |
| --- | --- | --- |
| 企业查询 | `GET /api/v1/tenants`、`GET /api/v1/tenants/{id}` | `system.tenants.view` 或 `system.tenants.manage` |
| 企业维护 | `POST /api/v1/tenants`、`PUT /api/v1/tenants/{id}`、`PUT /api/v1/tenants/{id}/status`、`DELETE /api/v1/tenants/{id}` | `system.tenants.manage` |
| 套餐列表与可授菜单 | `GET /api/v1/tenant-packages`、`GET /api/v1/tenant-packages/grantable-menus` | 允许查看或维护套餐，也允许查看或维护企业 |
| 套餐详情 | `GET /api/v1/tenant-packages/{id}` | `system.packages.view` 或 `system.packages.manage` |
| 套餐维护 | `POST /api/v1/tenant-packages`、`PUT /api/v1/tenant-packages/{id}`、`PUT /api/v1/tenant-packages/{id}/status`、`DELETE /api/v1/tenant-packages/{id}` | `system.packages.manage` |
| 企业授权与历史列表 | `GET /api/v1/tenants/{id}/feature-grants`、`GET /api/v1/tenants/{id}/feature-grants/history` | `system.tenants.view` 或 `system.tenants.manage`。历史详情还要匹配企业和历史记录两个标识 |

### 2.4 到期与提醒

| 规则 | 实现 |
| --- | --- |
| 剩余天数 | `ExpiryCalendar` 按上海日历日差计算；`0–7` 日与 `0–30` 日均含边界，负值为已过期 |
| 登录有效性 | 按实际截止时刻检查（不是日历日） |
| 提醒 | `ExpiryReminderService`（`GET /api/v1/expiry-reminders`、`PUT /api/v1/expiry-reminders`、`GET /api/v1/expiry-reminders/deliveries`）；参数 `tenant.expiry_reminder_days`（初值 `7,1`）、`tenant.expiry_reminder_channel`（`IN_APP`/`EMAIL`/`BOTH`） |
| 指定租户续期 | `PUT /api/v1/tenants/{id}/expire-time`，携带 `expireTime` 和 `version`，需 `system.tenants.manage` |
| 指定租户提醒 | `GET /api/v1/tenants/{id}/expiry-plan`、`GET /api/v1/tenants/{id}/expiry-deliveries` 需 `system.tenants.view` 或 `system.tenants.manage`。`PUT /api/v1/tenants/{id}/expiry-plan` 仅管理权限。`ExpiryReminderService` 仅在实际入队成功后写 `QueuedAt` |
| 到期投递名称 | `ExpiryDelivery.tenantName` 是到期企业的当前名称。`ExpiryReminderService.Deliveries` 先过滤分页，再按当页 `tenantId` 批量查名。该字段只读、不入库，企业已删除时可为空。指定租户查询按 `TenantId` 过滤，提醒设置页按当前接收域过滤，企业接收域还要求到期企业为本企业。`HistoryDialog.vue` 缺名显示 `—` |
| 授权历史 | `GET /api/v1/tenants/{id}/feature-grants/history/{historyId}` 需 `system.tenants.view` 或 `system.tenants.manage`，同时匹配租户和历史记录主键。未匹配返回 404。`FeatureGrants.vue` 显示操作人名称，名称缺失显示 `—` |
| 调度 | `tenant_expiry` 在宿主域运行。企业到期结算以当前有效状态与实际截止时刻为准 |

## 3. 组织、岗位、账号

以下权限按当前工作域核验。列表能打开不代表具备全部写操作或数据范围。

| 资源 | 查询 | 维护 | 要求 |
| --- | --- | --- | --- |
| 组织 | `GET /api/v1/orgs`、`GET /api/v1/orgs/{id}` | `POST /api/v1/orgs`、`PUT /api/v1/orgs/{id}`、`PUT /api/v1/orgs/{id}/status`、`DELETE /api/v1/orgs/{id}` | 读需 `dept.view` 或 `dept.manage`，写需 `dept.manage` |
| 岗位 | `GET /api/v1/positions`、`GET /api/v1/positions/{id}` | `POST /api/v1/positions`、`PUT /api/v1/positions/{id}`、`PUT /api/v1/positions/{id}/status`、`DELETE /api/v1/positions/{id}` | 读需 `position.view` 或 `position.manage`，写需 `position.manage` |
| 角色 | `GET /api/v1/roles`、`GET /api/v1/roles/{id}` | `POST /api/v1/roles`、`PUT /api/v1/roles/{id}`、`PUT /api/v1/roles/{id}/status`、`DELETE /api/v1/roles/{id}` | 读需 `role.view` 或 `role.manage`，写需 `role.manage` |
| 账号 | `GET /api/v1/users`、`GET /api/v1/users/{id}` | `POST /api/v1/users`、`PUT /api/v1/users/{id}`、`PUT /api/v1/users/{id}/status`、`DELETE /api/v1/users/{id}` | 读允许 `user.view`、`user.manage`、`user.assign`、`user.reset_password`、`user.unlock` 任一，表中写操作需 `user.manage` |

- 候选接口 `GET /api/v1/users/options` 允许 `dept.manage` 或 `user.view`。`GET /api/v1/roles/options` 接受角色查看、管理或上表任一账号读取权限。
- `PUT /api/v1/users/{id}/roles`、`POST /api/v1/users/{id}/reset-password`、`POST /api/v1/users/{id}/unlock` 依次需要 `user.assign`、`user.reset_password`、`user.unlock`，均接受 `user.manage`。`GET /api/v1/users/{id}/avatar` 需要 `user.view`。
- 本人资料使用 `GET /api/v1/account/profile` 和 `PUT /api/v1/account/profile`，个人偏好使用 `GET /api/v1/account/preferences` 和 `PUT /api/v1/account/preferences`。本人头像由 `POST /api/v1/account/avatar`、`GET /api/v1/account/avatar/{fileId}`、`DELETE /api/v1/account/avatar` 维护。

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
| 扩展字段 | `jobNum`（工号）、`managerUserId`、`joinDate`、`sortNo`、`remark` |
| 账号类型 | `AccountType=999` 为宿主超管，`888` 为企业专用管理员。`Access.Admin` 包含两者，跨企业管理检查 `Access.Super` |
| 细粒度权限 | `user.view` / `user.manage` / `user.assign`（分配角色）/ `user.reset_password` / `user.unlock` / `user.sessions`（会话管理） |
| 会话列表 | 均需 `user.sessions`。`GET /api/v1/users/{id}/sessions` 可查本人，查其他账号须 `auth.session_admin=BOTH` 并在可见范围内。`GET /api/v1/users/sessions` 按组织查询也要求 `BOTH`。`isCurrent` 标识当前连接 |
| 下线范围 | `DELETE /api/v1/users/{id}/sessions/{sid}` 仅下线指定终端，需 `BOTH`。`DELETE /api/v1/users/{id}/sessions` 省略 `sid` 会下线目标账号所有终端，允许 `ALL` 或 `BOTH`。`SELF` 禁止管理端下线，两种操作都不能下线本人。非管理员仅可操作范围内的普通账号，指定会话不存在返回 404 |
| 锁定 | `login.maxAttempts`（5）、`login.lockMinutes`（15）；`AccountLockService` + `ILockNotification` 按已配置规则通知管理员；`GET /api/v1/users/lock-history` |
| 密码 | 最小长度 `password.minLength`（8–128）；一次性口令 `auth.temporary_minutes`（30）；强度分 `auth.minimum_score`（0–4，默认 3）、`auth.check_score_on_login`；创建/重置仅一次返回初始密码，首次登录强制改密 |
| 头像 | PNG、JPEG、WebP，最大 2 MiB。`POST /api/v1/users/{id}/avatar` 和 `DELETE /api/v1/users/{id}/avatar` 管理员工头像。上传由 [ProfileService](../../server/src/LuXiu.Core/Modules/Tenancy/Services/ProfileService.cs) 调用 SkiaSharp 服务校验实际图像 |
| 脱敏 | 本人资料可显示手机号，列表与登录信息使用掩码。员工与部门会话的登录 IP 默认脱敏，查看原文须另有 `audit.ip` 并确认。见[在线用户](ops-and-audit.md) |
| 导入 | 见 [接口契约与错误体系](../foundation/api-and-errors.md) 的组织导入章节 |

### 3.4 角色与数据范围（`sys_role` / `sys_role_menu` / `sys_role_org`）

| 规则 | 说明 |
| --- | --- |
| 角色字段 | `code`、`name`、`dataScope`、`sortNo`、`status`、`remark`、`menuIds`、`permissionCodes`、`permissionScopes`（按权限码的 `DataScope` + `CustomOrgIds`） |
| 数据范围 | `1` 全部数据、`2` 本组织及以下、`3` 仅本组织、`4` 仅本人、`5` 自定义组织（字典 `data_scope`） |
| 授权校验 | `RoleService.ValidateRole`：非管理员只能授予自身已有权限与可见部门范围；`dataScope=5` 的自定义组织必须存在且启用；不能编辑自己所属角色（`ROLE_SELF_EDIT_FORBIDDEN`）；有成员的角色不可删除（`ROLE_IN_USE`）；停用角色不可分配（`ROLE_DISABLED`） |
| 成员管理 | `GET /api/v1/roles/{id}/users`、`POST /api/v1/roles/{id}/users`、`DELETE /api/v1/roles/{id}/users`、`GET /api/v1/roles/{id}/candidate-users`（`role.manage`） |
| 生效计算 | 见 [系统总体架构](../foundation/architecture.md) 的 RBAC 与数据权限链路 |

## 4. 菜单权限矩阵

### 4.1 菜单模型（`sys_menu`）

| 字段 | 说明 |
| --- | --- |
| `code` / `parent_id` / `sort_no` | 全局唯一编码、上级、排序 |
| `super_admin_only` | 对应 `MenuInput.superAdminOnly`，必须显式提交布尔值。仅超管可见的节点不能分配给企业 |
| `menu_type` | `GROUP`（分组）、`ROUTE`（页面）、`BUTTON`（按钮权限）；前端类型还支持 `EXTERNAL`（外链）与 `REPORT`（报表） |
| `permission_code` | 关联权限码（按钮与页面均可携带） |
| `route_path` / `component` / `url` / `open_mode` / `report_id` | 路由、组件、外链、打开方式、关联报表 |
| `title` / `title_key` / `icon` | 标题、本地化键、图标 |
| `visible` / `status` / `built_in` | 是否显示在导航、是否启用、是否为内置节点 |
| `keep_alive` / `affix_tab` | 切换页签是否缓存、是否常驻页签（`home` 内置为 true） |

### 4.2 内置根分组与模块（`ModuleMenuSeed` 实查 10 组）

| 根菜单 | 可见范围 | 页面 |
| --- | --- | --- |
| 系统运营 | 仅超管 | 租户管理、租户套餐 |
| 组织与权限 | 按授权 | 组织架构、岗位管理、角色管理、账号管理 |
| 系统配置 | 按授权，菜单管理仅超管 | 菜单管理、字典管理、多语言管理、翻译词条、参数配置、品牌设置、行政区划、认证集成 |
| 文件与存储 | 按授权 | 对象存储、文件资料 |
| 审计与运维 | 按授权 | 审计日志、运行日志、运维监控、定时任务、在线用户、缓存监控、接口文档 |
| 开放接口 | 按授权 | 开放应用、开放 API 调用记录 |
| 开发工具 | 按授权 | 代码生成器、表单构建器、图标库 |
| 协作办理 | 按授权 | 公告管理、站内消息中心、通知规则 |
| 报表与打印 | 按授权 | 数据集目录、统计报表、打印模板 |
| OA 审批 | 按授权 | 发起申请、我的申请、审批中心、流程管理 |

[ModuleMenuSeed](../../server/src/LuXiu.Core/SeedData/ModuleMenuSeed.cs) 和 [MenuSeed](../../server/src/LuXiu.Core/SeedData/MenuSeed.cs) 在主库补齐缺少的节点，使用稳定主键。10 个分组、40 条路由与 43 个按钮共 93 个节点。工作台和个人账户是根级路由。租户管理、租户套餐、菜单管理仅超管可见。权限码分别使用 `system.tenants.*`、`system.packages.*` 和 `menus.manage`。

全局菜单只保存一份。`Access.EnabledMenus` 按启用状态和父子关系构树，企业排除超管专属节点后按 `FeaturePolicy.Limit` 过滤。普通账号再与启用角色的菜单授权取交集。企业管理员也受企业授权限制。超管可以操作全局菜单，但切入企业后给角色授权时，`Access.Grantable` 只返回该企业获准节点。图标、停用和授权变动在后续请求中重新计算，见[菜单测试](../../server/tests/LuXiu.Tests/MenuIconTests.cs)。

40 条路由均有离线图标。翻译词条、审计日志与运行日志分别使用 `Translate`、`FileSafety`、`SystemLog`。企业可维护获准菜单的业务译文，候选项由 `GET /api/v1/lang-texts/menu-options` 提供，权限为 `languages.manage`。

### 4.3 菜单接口

| 接口 | 权限 |
| --- | --- |
| `GET /api/v1/menus/my` | 登录即可（返回当前身份可用菜单树，含译文与 `keepAlive`/`affixTab`） |
| `GET /api/v1/roles/grantable-menus` | `role.view` / `role.manage` |
| `GET /api/v1/menus`、`GET /api/v1/menus/{id}`、`POST /api/v1/menus`、`PUT /api/v1/menus/{id}`、`DELETE /api/v1/menus/{id}` | 仅超管，需 `menus.manage`。列表可按 `superAdminOnly` 过滤 |
| `GET /api/v1/open/menus` | 开放应用签名（`menus.read`） |

## 5. 认证集成（外部身份）

| 能力 | 规则 |
| --- | --- |
| 维护入口 | `GET /api/v1/auth-providers`、`POST /api/v1/auth-providers`、`PUT /api/v1/auth-providers/{id}`、`DELETE /api/v1/auth-providers/{id}`、`POST /api/v1/auth-providers/{id}/test`。宿主与企业均按 `AuthProviderService.Require` 判断，查看需 `settings.view`/`settings.manage`，写入与探活需 `settings.manage`；编辑请求体带 `version`，删除在查询串带 `version` |
| 密钥 | 仅写入，读取返回掩码；更新传空值或 `******` 保留原密钥；更改密钥接收端需重新提交 |
| LDAP | `configJson` 含 `host/port/useSsl/baseDn/bindDn/userFilter/accountAttr/nameAttr/emailAttr`；部署方通过 `Authentication__AllowedLdapServers`（如 `directory.example.org:636`，逗号分隔）白名单放行，未指定时拒绝连接；需能读取稳定 `entryUUID`/`objectGUID`；留空 `bindDn` 表示匿名搜索 |
| 企业 OAuth | `OAuthProviderService` 按企业微信、钉钉或飞书的提供方协议获取外部身份。服务端校验 HTTPS 端点，秘密不随前端跳转传递 |
| OIDC 配置 | [ProviderConfig](../../server/src/LuXiu.Core/Modules/Tenancy/Domain/ProviderConfig.cs) 要求 `issuer`、`clientId`、`redirectUri` 和包含 `openid` 的 `scope`。默认从颁发者的发现文档加载，可配置 `metadataAddress` 或限定 `jwksUri`。离线公钥方式提交只含公钥的 `jwks` 与明确的 `authorizeUrl`、`tokenUrl`，不能再指定发现文档或远程公钥地址 |
| OIDC 回调 | [OidcService](../../server/src/LuXiu.Core/Modules/Tenancy/Services/OidcService.cs) 使用授权码、PKCE S256、nonce 和签名 ID Token。验证签名、颁发者、受众、有效期和主体，用户信息端点返回的 `sub` 必须与令牌相同。远程公钥轮换时仅刷新一次元数据，授权码不重复兑换。私网身份源须由宿主配置精确的 `Oidc:TrustedOrigins`，见[部署要求](../../ops/部署与恢复.md) |
| 登录流程 | `GET /api/v1/auth/providers?tenantCode=` 获取可用身份源。LDAP 登录走 `POST /api/v1/auth/ldap`。OAuth 走 `POST /api/v1/auth/oauth/{providerId}/authorize` → 前端暂存 `state` 与 `providerId` → 回调核对 `state`（5 分钟、单次使用）后提交 `code` + `state`；绑定时 `authorize` 传 `bind=true` 并携带原会话 Bearer |
| 边界 | **账号由管理员预先创建，只有已绑定身份才能通过外部认证登录**；未绑定返回 403 `EXTERNAL_IDENTITY_UNBOUND`，同名账号不自动关联；LDAP 绑定走 `POST /api/v1/account/bindings/ldap`，查询用 `GET /api/v1/account/bindings`，解绑用 `DELETE /api/v1/account/bindings/{id}` |
| 外部姓名 | OIDC 优先取 `name`，其次 `nickname`。其他 OAuth 提供方检查 `name` 和 `nick`，LDAP 读取 `nameAttr`。`UserIdentity.NameForDisplay` 去掉首尾空白，排除空姓名和与 `externalId` 相同的值。无有效姓名时，绑定回调和本人绑定列表均返回空姓名 |
| 查询与展示 | `ExternalAuthController.Bindings` 查询本人绑定时再次规范化姓名，已有记录也不会把外部标识当作姓名返回。`AccountBindings.vue` 的 `bindingName` 通过 `relationName` 排除缺名、标识重名和含连续 15 位以上数字的文本，纯数字姓名也显示 `—`，不使用外部账号或标识补位 |

## 6. 前端实现要点

| 能力 | 实现 |
| --- | --- |
| 统一目录页 | `DirectoryPage.vue` + `resources.ts` 用同一套列表/编辑/详情渲染 `tenants`、`tenant-packages`、`menus`、`orgs`、`positions`、`roles`、`users`（以及字典类型/字典项），字段与列由 `resources` 声明 |
| 字段显隐 | `visibleFields`：独立库才显示 `dbType/configId/connection/slaveConnections`；菜单按 `menuType` 显示路由/外链/报表字段；`customOrgIds` 仅 `dataScope=5` 显示 |
| 敏感字段 | `secrets = ['connection','slaveConnections','initialPassword','adminPassword']` 为空时不提交（保留原值） |
| 权限判定 | `writable(session, resource, row, type)`：普通资源看 `resources[resource].manage`；字典按宿主/企业与 `ownerScope` 细分；枚举字典不可编辑 |
| 目录详情与编辑 | `RecordDetails.vue` 显示负责人、主管、组织、岗位及角色的可读名称，缺名显示 `—`。`RecordEditor.vue` 在已选对象不属于当前可选范围时保留禁用项并使用已有名称或 `—`，不回退数字 ID |
| 角色授权 UI | `MenuChoices.vue`（菜单树多选）、`PermissionScopes.vue`（按权限码设置数据范围与自定义部门）、`RoleMembers.vue`（成员增删） |
| 账号 UI | `EmployeeActions.vue`（分配角色/重置密码/解锁）、`EmployeeSessions.vue`（会话下线）、`ImportCsvDialog.vue`（CSV/XLSX 导入） |
| 套餐与授权 | `FeatureGrants.vue`（租户功能授权、预览、历史）。`DirectoryPage.vue` 传入的租户名称与授权弹窗标题均去除首尾空白，缺名显示 `—`，不回退到租户 ID |
| 授权与会话弹窗 | `FeatureGrants.vue`、`EmployeeSessions.vue`、`RoleMembers.vue` 使用紧凑表格与贴底分页。企业到期筛选取 `tenant_expiry_bucket`，导入模式取 `import_mode`，缺默认值不自动选择 |
| 身份页 | `AccountLoginPage.vue` 按域名加载品牌与认证方式。`AltchaVerificationDialog.vue` 在本地求解。`useSignIn.ts` 和 `LoginVerification.vue` 处理验密后的选企、动态口令与会话安装。`OAuthCallbackPage.vue` 与 `EmailLinkPage.vue` 处理回调。`ProfileAvatar.vue` 用 Cropper.js 裁剪头像，`TotpSettings.vue` 管理动态口令 |
| 当前身份与权限 | `sessionStore.ts` 的 `allowed` 检查会话、强制改密状态和权限码，非超管不能使用 `system.*` 或 `menus.manage`。`ProfilePage.vue` 在有当前身份和企业信息、无需强制改密且 `inOriginTenant` 为真时显示绑定区，超管切入企业时隐藏。见[当前身份测试](../../web/tests/currentIdentity.test.ts) |

## 7. 常见注意事项与 `AGENTS.md` 红线关联

1. **账号只能由管理员人工开户**（二.3）：不得引入外部认证自动开户或自助注册；外部身份与站内账号严格 1:1。
2. **必填字段严格校验**（二.2）：组织 `parentId/orgType/sortNo/status`、岗位排序与状态、账号 `employeeStatus/employmentType/status`、角色 `dataScope`、开户 `tenantType/status/adminAccount/adminRealName` + 套餐或 `grantedMenuIds` 均必填，缺填直接 400。
3. **无代码默认值**（二.2）：根组织类型与排序只能来自全局参数 `org.root_type`、`org.root_sort_no`；前端不得为下拉自动选第一项。
4. **禁止裸露雪花 ID 与内部枚举码**（一.7）：角色/岗位/部门/用户引用一律显示名称（`OaReadService.Names`、`OutputLabels`、`DirectoryPage` 的 `leaderName`/`orgName`/`posNames` 列）；状态与类型用字典标签。
5. **授权不得越权**：非管理员只能授予自身权限与可见部门范围；套餐变更需显式同步才生效。
6. **会话与密码安全**：初始密码与临时口令仅返回一次，不得写入日志或文档；管理员不能通过会话入口下线本人。

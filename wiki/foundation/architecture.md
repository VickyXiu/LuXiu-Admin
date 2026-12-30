---
title: 系统总体架构：多租户隔离、认证与 RBAC/数据权限链路
module: foundation.architecture
scope: fullstack
code_paths:
  - server/src/LuXiu.Web.Entry/Program.cs
  - server/src/LuXiu.Web.Entry/Infrastructure/
  - server/src/LuXiu.Core/Infrastructure/
  - server/src/LuXiu.Core/SqlSugar/
  - web/src/router/
  - web/src/modules/identity/stores/sessionStore.ts
updated: 2026-12-29
---

# 系统总体架构：多租户隔离、认证与 RBAC/数据权限链路

**一句话结论**：LuXiu 采用「单体后端 + SPA 前端」架构；后端在一次请求内用 `Database`/`Store` 完成租户路由与全局过滤，用 `ApiGuard` 过滤器统一完成身份、权限、审计与本地化，权限模型是「菜单即权限码 + 角色授权 + 按动作叠加的数据范围」。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 | 说明 |
| --- | --- | --- |
| 启动与管线 | `server/src/LuXiu.Web.Entry/Program.cs` | 环境校验 → 监听地址 → 依赖注册 → 发号租约 → `Bootstrap` → 中间件管线 |
| 宿主基础设施 | `server/src/LuXiu.Web.Entry/Infrastructure/InfrastructureRegistration.cs`、`ServiceRegistration.cs`、`WebApiRegistration.cs`、`HostConfiguration.cs` | 数据库/认证/Redis/SignalR/事件、业务服务、CORS/控制器/Swagger、环境隔离校验 |
| 接口守卫与审计 | `server/src/LuXiu.Web.Entry/Infrastructure/ApiGuard.cs`、`Errors.cs`、`SignatureGateway.cs` | 权限校验 + 审计落库、统一错误体、开放接口验签与幂等 |
| 身份与权限上下文 | `server/src/LuXiu.Core/Infrastructure/Access.cs` | 租户身份、菜单授权、权限码集合、数据范围计算 |
| 会话与刷新 | `server/src/LuXiu.Core/Infrastructure/Sessions.cs`、`RefreshTickets.cs`、`Modules/Tenancy/Services/AuthService.cs` | Redis/内存会话、刷新令牌轮换、登录与换发 |
| 租户数据路由 | `server/src/LuXiu.Core/Infrastructure/Database.cs`、`SqlSugar/Store.cs`、`SqlSugar/Actor.cs` | 每租户 `Store`、全局过滤器、乐观锁、事务与审计主体 |
| 迁移与种子 | `server/src/LuXiu.Core/SqlSugar/Migrations/*`、`Infrastructure/Bootstrap.cs`、`SeedData/*` | 版本账本、启动锁、参数/菜单/字典/任务/语言种子 |
| 前端会话与路由 | `web/src/modules/identity/stores/sessionStore.ts`、`web/src/router/index.ts`、`web/src/router/adminRouteRegistry.ts` | 令牌、身份、菜单、字典上下文与路由守卫 |
| 组件与样式 | `web/src/main.ts`、`App.vue`、`assets/styles/{palettes,tokens,tailwind}.css` | TDesign Vue Next + Tailwind CSS v4。主题、密度、动效由文档根节点传递至页面和挂载在 `body` 的弹层，见[前端与 UI 底座](frontend-and-ui.md) |

## 2. 分层架构

```mermaid
flowchart TB
  subgraph Web["web/（Vue 3 SPA + TDesign Vue Next + Tailwind CSS v4）"]
    W1["router/index.ts + adminRouteRegistry.ts<br/>路由守卫 / 权限判定 canOpenRoute"]
    W2["modules/identity/stores/sessionStore.ts<br/>令牌 · 身份 · 菜单 · 字典"]
    W3["utils/apiClient.ts<br/>openapi-fetch + 401 续期 + 错误解析"]
    W4["layout/AdminLayout.vue<br/>页签 · KeepAlive · 导航布局"]
  end

  subgraph Host["server/src/LuXiu.Web.Entry（宿主）"]
    H1["Program.cs 管线"]
    H2["Errors → Swagger → Routing → CORS → SignatureGateway → AuthN/AuthZ"]
    H3["ApiGuard（Order = -3000）<br/>身份 · 权限 · 分页 · 变更快照 · 审计"]
    H4["Hubs/RealtimeHub.cs（/hubs/realtime）"]
  end

  subgraph App["server/src/LuXiu.Application（企业业务）"]
    A1["Modules/Collaboration（公告 · 消息 · 通知 · 工作台）"]
    A2["Modules/Oa（审批引擎）"]
    A3["Modules/Reporting（报表 · 打印）"]
    A4["Infrastructure/BusinessModules.cs + ApplicationSchema.cs"]
  end

  subgraph Core["server/src/LuXiu.Core（平台底座）"]
    C1["Modules/Tenancy · Organization · Configuration · File · Operations · OpenApi · Devtools"]
    C2["Infrastructure（Access · Sessions · Database · Captcha · Pagination · Workbooks）"]
    C3["SqlSugar（Store · Actor · Migrations）"]
    C4["Localization · SeedData · EventBus · Locking"]
  end

  subgraph Infra["外部依赖"]
    I1[("MySQL / SQL Server / SQLite / Oracle / PostgreSQL")]
    I2[("Redis（会话 · 锁 · 事件 · SignalR）")]
    I3["数据保护密钥环 Storage.Directory/keys"]
  end

  Web -->|HTTP /api/v1 + WebSocket| Host
  Host --> App
  App --> Core
  Core --> Infra
```

依赖方向固定为 `LuXiu.Web.Entry → LuXiu.Application → LuXiu.Core`（`server/README.md` 与 `*.csproj` 一致）；平台调用上层业务时在 Core 定义接口（如 `INoticeSchedule`、`IApprovalSchedule`、`IFileReference`、`IDictionaryReferences`），由 Application 提供实现。

## 3. 请求管线与关键流程

### 3.1 启动顺序（`Program.cs` 实查）

```mermaid
sequenceDiagram
  participant P as Program
  participant C as Configuration
  participant S as SnowIdLease
  participant B as Bootstrap
  P->>C: HostConfiguration.ValidateEnvironmentTargets（开发/测试必须显式指定主库与缓存目标）
  P->>C: HostConfiguration.ListenUrl（urls/http_ports 优先，否则 Server:Address+Port/DevelopmentPort/TestingPort）
  P->>P: AddStructuredLogging / AddInfrastructure / AddApplicationServices / AddWebApi
  P->>S: SnowIdLease.Acquire()（先抢发号租约，再访问数据库）
  P->>B: Bootstrap.Initialize()（启动锁 → 结构检查 → 迁移 → 种子 → 各租户库）
  P->>P: PreviewOnly / ExitAfterInitialization 时直接 return（不起 HTTP）
  P->>P: Errors → UseSwagger → UseRouting → UseCors → SignatureGateway → UseAuthentication → UseAuthorization
  P->>P: MapHub("/hubs/realtime") + MapControllers
```

### 3.2 一次业务请求的身份与权限链路

```mermaid
flowchart LR
  R["HTTP 请求"] --> SG{"带 OpenScope?"}
  SG -- 是 --> SIG["SignatureGateway<br/>验签 · 限流 · 幂等 · 调用记录"]
  SIG --> AG["ApiGuard"]
  SG -- 否 --> AG
  AG --> A1{"匿名接口?"}
  A1 -- 是 --> ACT["执行动作（按域名/tenantCode 定位租户）"]
  A1 -- 否 --> A2["auth.Authenticate → Access.Load(origin, target)"]
  A2 --> A3{"mustChangePassword?"}
  A3 -- 是 --> A4["仅允许 auth/me · auth/logout · account/password · account/profile"]
  A3 -- 否 --> A5{"AllowCrossTenant?"}
  A5 -- 是 --> A6["仅平台身份可跨租户"]
  A5 -- 否 --> A7["RequirePermission：任一权限码命中"]
  A6 --> A7
  A7 --> A8["Query.ConfigureSize（当前租户分页上限）"]
  A8 --> A9["非 GET：db.TrackChanges() 记录变更快照"]
  A9 --> ACT
  ACT --> AU["非 GET 或 5xx：写入 sys_audit_log<br/>（失败且为 RUNTIME 时写入 RuntimeLogSpool）"]
```

`ApiGuard` 关键事实：
- `Order = -3000`，在动作执行前完成校验，在 `finally` 中写审计；
- 审计 `LogType` 由 `Audits.Category(action, status)` 判定（`LOGIN` / `OPERATION` / `RUNTIME`）；
- 审计写入目标库按 `entry.TenantId` 选择当前库或目标租户库；仅 `RUNTIME` 类失败时进入运行日志暂存（`RuntimeLogSpool`）。

### 3.3 认证与会话

| 环节 | 实现 | 关键点 |
| --- | --- | --- |
| 登录 | `POST /api/v1/auth/login`（`AuthController` + `AuthService`） | 域名匹配租户（`Tenant.Host`），未匹配使用 `tenantId` 或平台租户；验证码按租户参数校验 |
| 令牌 | JWT（`ValidIssuer=LuXiu`、`ValidAudience=LuXiu.Web`、HS256、`ClockSkew=Zero`） | 访问令牌 2 小时；刷新令牌 7 天，轮换后旧令牌吊销（`RefreshTickets`） |
| 会话存储 | `RedisSessions` / `MemorySessions`（`Sessions.cs`） | Redis 键 `{namespace}:{tenantId}:session:{userId}`，在线索引为有序集合 `{namespace}:active-users`；验证码用 `GETDEL` 原子消费（需 Redis ≥ 6.2） |
| 会话失效 | `Session.ComputeStamp` | 由来源/目标租户 `session_stamp` 与用户 `SecurityStamp` 计算，停用、改密、到期即失效 |
| 时限策略 | 租户参数 `auth.session_idle_minutes`、`auth.session_max_minutes`、`auth.session_limit` | `session_limit` 内置初值 `0`（不限）；仅 Development/Testing 可 `Redis:InMemory=true` |
| 外部认证 | `ExternalAuthController`、`AuthProviders`、`LdapAuthenticator`、`OAuthProviderClient` | 仅允许已绑定身份登录，未绑定返回 403 `EXTERNAL_IDENTITY_UNBOUND`；无自动开户、无自助注册 |
| 实时通道 | `MapHub<RealtimeHub>("/hubs/realtime")` | 连接时校验 JWT 与有效会话；多节点通过同一 Redis 命名空间转发 |

### 3.4 多租户隔离

```mermaid
flowchart TB
  T["Tenant（sys_tenant）"] --> TT{"tenant_type"}
  TT -- "1 共享库" --> S1["Store(主库连接, tenantId)<br/>全局过滤器 tenant_id = Owner"]
  TT -- "2 独立库" --> S2["Store(租户连接 / SQLite tenant-&lt;configId&gt;.db)<br/>独立迁移账本 scope = TENANT"]
  S1 --> M["主库 sys_schema_migration（MAIN）"]
  S2 --> M2["租户库 sys_schema_migration（TENANT）"]
  S1 --> F["QueryFilter：ISoftDelete !IsDeleted<br/>ITenantIdFilter TenantId == Owner"]
  S2 --> F
```

| 机制 | 代码 | 规则 |
| --- | --- | --- |
| 路由 | `Database.For(Tenant)` / `Database.Route(Tenant)` | 独立库连接串用数据保护（`LuXiu.Db.v1`）加密存储，回读为掩码；SQLite 不支持从库 |
| 过滤 | `Store` 构造函数 | 每个 `Store` 独立 `SqlSugarClient`，同时注册软删除与租户过滤器，避免同异步流共享连接互相覆盖 |
| 写入 | `Store.Add` / `Save` / `Remove` | `Save` 以 `Id + Version + tenant_id + !IsDeleted` 乐观锁更新，冲突抛 `VERSION_CONFLICT`；`Remove` 为软删除 |
| 事务 | `Store.Atomic` / `AfterCommit` | 本地事务提交后执行回调，回滚丢弃；事件在事务内 `IEventPublisher.Publish` |
| 审计主体 | `Actor` / `Database.SetActor` | `USER` / `SYSTEM` / `OPEN_API`；更新保留创建主体 |
| 时区 | `Database.ConfigureSession` | MySQL 连接打开时 `SET time_zone = '+00:00'`；接口时区由 `Json:TimeZone` 控制 |
| 多节点 | `SnowIdLease`、`IDistributedLock`、SignalR backplane | 共享 Redis 命名空间、签名密钥与 `Storage.Directory/keys` 密钥环，各节点不同 `SnowId__WorkerId` |

### 3.5 RBAC 与数据权限链路

```mermaid
flowchart TB
  U["User"] --> UR["sys_user_role"]
  UR --> R["Role（status = 1）"]
  R --> RM["sys_role_menu（可带 DataScope + OrgIds）"]
  RM --> M["Menu（PermissionCode / Scope / BuiltIn / Revoked）"]
  M --> P["Access.Permissions（权限码集合）"]
  R --> RO["sys_role_org（自定义组织）"]
  P --> V["Access.VisibleOrgs(action)"]
  RM --> V
  RO --> V
  V --> C["Access.CheckRow(action, orgId, ownerId)"]
```

| 规则 | 代码 | 说明 |
| --- | --- | --- |
| 菜单即权限 | `Access.EnabledMenus` / `TenantMenus` | 仅 `status=1 && !Revoked` 且在当前作用域（`OrganizationRules.InScope`）内的菜单参与授权；父级停用即移除子树 |
| 角色授权 | `Access.Load` | 非管理员按 `UserRole → Role → RoleMenu` 计算 `Granted`；命中子节点且 `Implies(子权限, 父权限)` 时自动补父级 |
| 权限码集合 | `Access.Load` 末尾 | `Admin`（超管 `AccountType=999` 或管理员 `888`）获得全部；否则仅 `Granted` 菜单的 `PermissionCode`，且非平台仅取 `BuiltIn` |
| 隐含关系 | `Access.Implies` | `*.manage` 隐含同模块 `*.view`；`oa.*`、`file.*`、`user.*` 有显式白名单 |
| 数据范围 | `Access.VisibleOrgs` | 1 全部（返回 `null` 不限）｜2 本组织及以下｜3 仅本组织｜4 仅本人（`IncludesSelf`）｜5 自定义组织（`RoleOrg` 或授权行 `OrgIds`）；按动作合并多个角色 |
| 行级校验 | `Access.CheckRow` | 范围不含该行且非「本人」时拒绝 |
| 平台边界 | `Access.Require` | 非平台身份访问 `platform.*` 一律拒绝；`AllowCrossTenant` 仅平台可用 |
| 功能上界 | `FeaturePolicy.Limit` | 套餐授权（`TenantFeatureGrant.GrantedMenuIds`）决定企业可用菜单上界；无授权记录时仅保留 `home`/`account`/`messages` 等基础页面 |
| 授权下放约束 | `Roles.ValidateRole` | 操作者只能授予自身权限与可见部门范围内的权限与数据范围 |

## 4. 常见注意事项与 `AGENTS.md` 红线关联

开发期按长期扩展需要选择架构、框架和设计体系，不因改动量或重构成本保留历史包袱。优先复用成熟、活跃、可离线使用的主流方案，引入新库前须向负责人说明并取得确认。

1. **禁止外部认证自动开户与自助注册**（`AGENTS.md` 二.3）：代码仅支持「管理员人工开户 + 已绑定身份登录」，新增认证能力时不得引入 `AutoProvision`。
2. **禁止写死业务数据与历史兼容**（二.1）。下拉选项来自字典或业务接口。前端按当前注册路由匹配地址，未匹配时显示缺失页。`tenant_type` 和 `data_scope` 直接使用当前字典标签，不做历史名称替换。
3. **无代码默认值原则**（二.2）：默认值只能来自系统参数或字典 `isDefault=true`；`sessionStore.ts` 的 `initialStatus`/`initialChoice` 即遵循该规则（无默认项返回 `undefined`）。
4. **行政区划**（二.4）：新系统与新租户 `sys_region` 为空，仅提供只读查询与高德同步，无内置旧区划种子。
5. **桌面与验证进程**（三.2）：默认不操作桌面鼠标、键盘或抢占焦点，不动用户原有浏览器标签页。本机 Visual Studio 已打开且后端代码改动需要重启运行中的后端（如 `5180`）时，已获授权直接通过该窗口重启后端调试会话，随后立即释放窗口控制并清理辅助进程。验证结束须关闭并复核临时标签页，停止额外启动的临时服务并确认端口释放。
6. **Git 纪律**（三.4）：未经负责人明确指示，禁止 `git commit` / `git push`。
7. **多节点部署必须共享**：Redis 命名空间、`Jwt:Secret`、`Storage.Directory/keys` 密钥环，并为每个节点分配不同 `SnowId__WorkerId`；否则会出现会话失效、密文无法解密或发号冲突。
8. **旧连接串优先**：`ConnectionStrings:Main` 非空时忽略整个 `DataSource` 段；`Redis:Connection` 非空时忽略分字段 Redis 配置（命名空间仍独立生效），宿主启动时会打印告警但不会输出凭据。

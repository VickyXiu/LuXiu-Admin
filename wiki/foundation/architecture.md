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
  - web/src/modules/tenancy/composables/sessionStore.ts
updated: 2026-12-31
---

# 系统总体架构：多租户隔离、认证与 RBAC/数据权限链路

LuXiu 采用单体 .NET 后端与 Vue 单页应用。宿主身份和目标工作域分别记录，企业按共享库或独立库隔离业务数据。主库保存全局菜单与内置基线，企业保存授权和配置差异。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 | 说明 |
| --- | --- | --- |
| 启动与管线 | `server/src/LuXiu.Web.Entry/Program.cs` | 环境校验 → 监听地址 → 依赖注册 → 发号租约 → `Bootstrap` → 中间件管线 |
| 宿主基础设施 | `server/src/LuXiu.Web.Entry/Infrastructure/InfrastructureRegistration.cs`、`ServiceRegistration.cs`、`WebApiRegistration.cs`、`HostConfiguration.cs` | 数据库/认证/Redis/SignalR/事件、业务服务、CORS/控制器/Swagger、环境隔离校验 |
| 接口守卫与审计 | `server/src/LuXiu.Web.Entry/Infrastructure/ApiGuard.cs`、`Errors.cs`、`SignatureGateway.cs` | 权限校验 + 审计落库、统一错误体、开放接口验签与幂等 |
| 身份与权限上下文 | `server/src/LuXiu.Core/Infrastructure/Access.cs` | 租户身份、菜单授权、权限码集合、数据范围计算 |
| 会话与刷新 | `server/src/LuXiu.Core/Infrastructure/Sessions.cs`、`RefreshTickets.cs`、`Modules/Tenancy/Services/AuthService.cs` | Redis/内存会话、刷新令牌轮换、登录与换发 |
| 登录路由与双因素 | [AccountDirectoryService](../../server/src/LuXiu.Core/Modules/Tenancy/Services/AccountDirectoryService.cs)、[SignInService](../../server/src/LuXiu.Core/Modules/Tenancy/Services/SignInService.cs)、[TotpService](../../server/src/LuXiu.Core/Modules/Tenancy/Services/TotpService.cs) | 主库定位候选、归属库验密、单次凭证与动态口令 |
| 租户数据路由 | `server/src/LuXiu.Core/Infrastructure/Database.cs`、`server/src/LuXiu.Core/SqlSugar/Store.cs`、`server/src/LuXiu.Core/SqlSugar/Actor.cs` | 每租户 `Store`、全局过滤器、乐观锁、事务与审计主体 |
| 结构与种子 | [EntitySchemaPlan](../../server/src/LuXiu.Application/Infrastructure/EntitySchemaPlan.cs)、[EntitySchemaSync](../../server/src/LuXiu.Core/SqlSugar/EntitySchemaSync.cs)、[Bootstrap](../../server/src/LuXiu.Core/Infrastructure/Bootstrap.cs) | 启动锁、模型发现、按差异同步表列与索引、按顺序同步全局基线 |
| 前端会话与路由 | `web/src/modules/tenancy/composables/sessionStore.ts`、`web/src/router/index.ts`、`web/src/router/adminRouteRegistry.ts` | 令牌、身份、菜单、字典上下文与路由守卫 |
| 组件与样式 | `web/src/main.ts`、`App.vue`、`web/src/assets/styles/{palettes,tokens,tailwind}.css` | TDesign Vue Next + Tailwind CSS v4。主题、密度、动效由文档根节点传递至页面和挂载在 `body` 的弹层，见[前端与 UI 底座](frontend-and-ui.md) |

## 2. 分层架构

```mermaid
flowchart TB
  subgraph Web["web/（Vue 3 SPA + TDesign Vue Next + Tailwind CSS v4）"]
    W1["router/index.ts + adminRouteRegistry.ts<br/>路由守卫 / 权限判定 canOpenRoute"]
    W2["useSignIn.ts + sessionStore.ts<br/>选企 · 二次验证 · 正式会话"]
    W3["utils/apiClient.ts<br/>openapi-fetch + 401 续期 + 错误解析"]
    W4["layout/AdminLayout.vue<br/>双栏分列 · 经典单栏 · 顶部通栏"]
  end

  subgraph Host["server/src/LuXiu.Web.Entry（宿主）"]
    H1["Program.cs 管线"]
    H2["Errors → Swagger → Routing → CORS → RateLimiter → SignatureGateway → AuthN/AuthZ"]
    H3["ApiGuard（Order = -3000）<br/>身份 · 权限 · 分页 · 变更快照 · 审计"]
    H4["Hubs/RealtimeHub.cs（/hubs/realtime）"]
    H5["Swagger UI 与 Scalar 共用 v1 描述<br/>Scalar 仅开发和测试"]
  end

  subgraph App["server/src/LuXiu.Application（企业业务）"]
    A1["Modules/Collaboration（公告 · 消息 · 通知 · 工作台）"]
    A2["Modules/Oa（发布版本 · Elsa 工作流 · 回调）"]
    A3["Modules/Reporting（报表 · 打印）"]
    A4["Infrastructure/BusinessModules.cs + EntitySchemaPlan.cs"]
  end

  subgraph Core["server/src/LuXiu.Core（公共底座）"]
    C1["Modules/Tenancy · Organization · Configuration · File · Operations · OpenApi · Devtools"]
    C2["Infrastructure（Access · Sessions · Database · Captcha · Pagination · Workbooks）"]
    C3["SqlSugar（Store · Actor · EntitySchemaSync）"]
    C4["Localization · SeedData · CAP 事务消息 · Quartz.NET 4 · DistributedLock.Redis"]
    C5["账号路由 · Otp.NET · Mapster · CsvHelper · SkiaSharp"]
  end

  subgraph Infra["外部依赖"]
    I1[("MySQL / SQL Server / SQLite / Oracle / PostgreSQL")]
    I2[("Redis（会话 · 锁 · 缓存 · Streams · SignalR）")]
    I4["本地文件卷 / S3 兼容对象存储"]
    I3["数据保护密钥环 Storage:Directory 下的 keys 目录"]
    I5["可选模型客户端与 MQTT Broker"]
  end

  Web -->|HTTP /api/v1 + WebSocket| Host
  Host --> App
  App --> Core
  Core --> Infra
```

依赖方向固定为 `LuXiu.Web.Entry → LuXiu.Application → LuXiu.Core`（`server/README.md` 与 `*.csproj` 一致）；公共模块调用上层业务时在 Core 定义接口（如 `INoticeSchedule`、`IApprovalSchedule`、`IFileReference`、`IDictionaryReferences`），由 Application 提供实现。

模块内部单向调用。`Api/` 绑定请求、执行鉴权并调用 `Services/`。服务访问本模块 `Entity/`、编排事务并调用 `Domain/` 纯规则。领域层不依赖数据库、IO 或 HTTP 上下文。前后端十个业务域按[目录对照表](../../README.md#-十大业务域)配对，跨模块协作只通过公开服务、Core 抽象或事件。公共图标位于 [components/icons](../../web/src/components/icons/)。

| 运行职责 | 装配与调用 |
| --- | --- |
| 数据与缓存 | SqlSugar 负责业务事务，FusionCache 保存按修订号分域的业务缓存。HybridCache 供探针和 OIDC 公共元数据使用。共享部署接入 Redis，详见[缓存与消息](backend-and-data.md) |
| 作业与事件 | Quartz.NET 4.11.0 根据数据库任务定义建立触发器。CAP 与业务库共用物理事务，提交后经 Redis Streams 或单机内存传输消息。任务调度和消息重试各有状态，见[运维与审计](../modules/ops-and-audit.md) |
| 集成与文件 | OpenID Connect 对接外部身份源，Polly 为命名 HTTP 客户端提供超时和熔断。文件服务按记录定位原存储，云端经 AWSSDK.S3 读写，见[存储约束](../modules/file-and-storage.md) |
| 数据输入与映射 | CsvHelper 解析组织与员工 CSV。Mapster 在启动时编译显式映射，权限和范围过滤由服务先完成。SkiaSharp 校验头像与站点图片 |
| 可选连接 | `Microsoft.Extensions.AI` 封装宿主注册的模型客户端。MQTTnet 提供 Broker 连接、发布与订阅。两者默认关闭，分别由 `Ai:Enabled` 和 `Mqtt:Enabled` 控制，见[运行机制](backend-and-data.md) |
| 业务界面 | TDesign 负责导航、树、表格与浮层，form-create 承载动态字段，LogicFlow 和 Dagre 处理流程画布，Vue I18n 负责文案。前端画布与 Elsa 的业务执行分工见[流程引擎](../modules/oa-workflow.md) |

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
  P->>B: Bootstrap.Initialize()（主库结构和种子 → 宿主目录 → 有效企业库与路由核对）
  P->>P: PreviewOnly / ExitAfterInitialization 时直接 return（不起 HTTP）
  P->>P: Errors → Swagger 与 UI → Routing → CORS → RateLimiter → SignatureGateway → 身份认证与授权
  P->>P: MapHub、MapControllers，开发和测试另注册 Scalar
```

### 3.2 一次业务请求的身份与权限链路

```mermaid
flowchart LR
  R["HTTP 请求"] --> RL["路由与 CORS 后进入分区限流中间件"] --> SG{"带 OpenScope?"}
  SG -- 是 --> SIG["SignatureGateway<br/>验签 · 限流 · 幂等 · 调用记录"]
  SIG --> AG["ApiGuard"]
  SG -- 否 --> AG
  AG --> A1{"匿名接口?"}
  A1 -- 是 --> ACT["执行动作（按域名/tenantCode 定位租户）"]
  A1 -- 否 --> A2["auth.Authenticate → Access.Load(origin, target)"]
  A2 --> A3{"mustChangePassword?"}
  A3 -- 是 --> A4["仅允许读取身份与资料、登出、改密"]
  A3 -- 否 --> A5{"AllowCrossTenant?"}
  A5 -- 是 --> A6["必须是宿主超管，包括已切入企业的超管"]
  A5 -- 否 --> A7["RequirePermission，每个特性内至少命中一项"]
  A6 --> A7
  A7 --> A8["Query.ConfigureSize（当前租户分页上限）"]
  A8 --> A9["非 GET：db.TrackChanges() 记录变更快照"]
  A9 --> ACT
  ACT --> AU["非 GET 或 5xx：写入 sys_audit_log<br/>（失败且为 RUNTIME 时写入 RuntimeLogSpool）"]
```

`ApiGuard` 关键事实：
- `Order = -3000`，在动作执行前完成校验，在 `finally` 中写审计；
- 审计 `LogType` 由 `AuditService.Category(action, status)` 判定（`LOGIN` / `OPERATION` / `RUNTIME`）；
- `ApiGuard` 从 `access.Origin` 取原操作人，从当前工作域取 `TargetTenantId`。切企动作记录为 `CHANGE_TENANT`，操作审计按 `AuditLog.TenantId` 路由。仅运行日志写入失败时进入 `RuntimeLogSpool`。

### 3.3 认证与会话

| 环节 | 实现 | 关键点 |
| --- | --- | --- |
| 登录 | `POST /api/v1/auth/login`（`LoginEntryService` 和 `SignInService`） | 绑定域名限定企业。统一入口通过主库 `sys_account_directory` 找出账号或邮箱候选，回到相应库验证。只在多个归属通过时请求选企 |
| 二次验证 | `POST /api/v1/auth/login/select-tenant`、`POST /api/v1/auth/login/verify-totp` | 按返回标志进入下一步。单次凭证绑定客户端及身份状态，各 120 秒。未完成已启用的 TOTP 时不签发正式会话，详见[认证流程](api-and-errors.md) |
| 登录地址 | `OnlineUserService` 与 `AuditService.MaskIp` | 会话保留登录时的连接地址。列表和详情默认脱敏，查看本域有效会话原文单独校验 `audit.ip` 并记录操作 |
| 令牌 | JWT（`ValidIssuer=LuXiu`、`ValidAudience=LuXiu.Web`、HS256、`ClockSkew=Zero`） | 访问令牌 2 小时；刷新令牌 7 天，轮换后旧令牌吊销（`RefreshTickets`） |
| 会话存储 | `RedisSessions` / `MemorySessions`（`Sessions.cs`） | Redis 键 `{namespace}:{tenantId}:session:{userId}`，在线索引为有序集合 `{namespace}:active-users`；验证码通过 `StringGetDelete` 原子消费，Redis 需支持 `GETDEL` |
| 会话失效 | `Session.ComputeStamp` | 由来源/目标租户 `session_stamp` 与用户 `SecurityStamp` 计算，停用、改密、到期即失效 |
| 时限策略 | 租户参数 `auth.session_idle_minutes`、`auth.session_max_minutes`、`auth.session_limit` | `session_limit` 内置初值 `0`（不限）；仅 Development/Testing 可 `Redis:InMemory=true` |
| 外部认证 | `ExternalAuthController`、`AuthProviderService`、`LdapAuthenticatorService`、`OAuthProviderService`、`OidcService` | 仅允许已绑定身份登录，未绑定返回 403 `EXTERNAL_IDENTITY_UNBOUND`；无自动开户、无自助注册 |
| 实时通道 | `MapHub<RealtimeHub>("/hubs/realtime")` | 连接时校验 JWT 与有效会话；多节点通过同一 Redis 命名空间转发 |

### 3.4 多租户隔离

```mermaid
flowchart TB
  O["Origin 原始操作人"] --> A["Access.Load"]
  A --> T{"目标工作域"}
  T -- "0 宿主" --> M["主库，宿主域"]
  T -- "1 共享库模式" --> S1["主库，按企业过滤"]
  T -- "2 独立库模式" --> S2["企业物理库，按企业过滤"]
  S1 --> B["Store.Effective 按业务键合并"]
  S2 --> B
  M --> G["全局单份内置基线"]
  G --> B
  M --> U["全局菜单与企业功能授权"]
```

`sys_tenant` 只登记真实企业。`SystemBranding` 表示宿主工作域，`Store.System = 0`。首次初始化有一名 `AccountType=999` 的超管，企业列表为空。企业开户只向目标数据域写入根组织、专用管理员和本地存储。物理库模型和配置合并详见[后端与数据底座](backend-and-data.md)。

`GET /api/v1/tenants/switchable` 返回可进入的真实企业。超管通过 `POST /api/v1/auth/change-tenant` 提交企业 ID 切入，提交 `{"tenantId":"0"}` 返回宿主。切入后保留超管权限，`originTenantId` 仍为 `"0"`，`tenantId` 与 `actingTenant.id` 指向目标企业。前端安装新会话并重载菜单与配置。代管横幅在顶栏下常驻，审计记录原操作人及目标工作域。详见[登录与切换](../modules/iam-and-tenant.md)。

| 机制 | 代码 | 规则 |
| --- | --- | --- |
| 路由 | `Database.Workspace`、`Database.For`、`Database.Route` | 按工作域选择存储。独立库主从连接加密保存并掩码返回，SQLite 不支持从库 |
| 过滤 | `Store` 构造函数 | 每个 `Store` 独立 `SqlSugarClient`，同时注册软删除与租户过滤器，避免同异步流共享连接互相覆盖 |
| 写入 | `Store.Add` / `Save` / `Remove` | `Save` 以 `Id + Version + tenant_id + !IsDeleted` 乐观锁更新，冲突抛 `VERSION_CONFLICT`；`Remove` 为软删除 |
| 事务 | `Store.Atomic` / `AfterCommit` | 事务内 `IEventPublisher.Publish` 写入同物理库的 CAP 消息。提交后释放待发缓冲并执行回调，回滚时一并丢弃 |
| 审计主体 | `Actor` / `Database.SetActor` | `USER` / `SYSTEM` / `OPEN_API`；更新保留创建主体 |
| 时区 | `Database.ConfigureSession` | MySQL 连接打开时 `SET time_zone = '+00:00'`；接口时区由 `Json:TimeZone` 控制 |
| 多节点 | `SnowIdLease`、`IDistributedLock`、SignalR backplane | 共享 Redis 命名空间、签名密钥与 `Storage:Directory` 下的 `keys` 密钥环，各节点不同 `SnowId__WorkerId` |

### 3.5 RBAC 与数据权限链路

普通企业账号的可用节点取角色授权和企业功能授权的交集。父级未获授权或停用时整棵子树不可用。账号类型决定对这棵树的访问方式。

| 规则 | 代码 | 说明 |
| --- | --- | --- |
| 导航树 | `Access.EnabledMenus`、`OrganizationRules.InScope` | 从主库加载启用的全局菜单，企业排除 `SuperAdminOnly`、`system.*` 及 `menus.manage` 节点。仅返回可达的树 |
| 企业授权 | `Access.TenantMenus`、`FeaturePolicy.Limit` | 按当前 `GrantedMenuIds` 过滤并要求父节点可达。没有授权时结果为空 |
| 普通账号 | `Access.Load` | 汇总启用角色及 `RoleMenu`，对可用节点核对授权，满足 `Implies` 时补父级读取权限。`directPermissions` 标识直接授予的权限 |
| 企业管理员 | `AccountType=888` | 获得本企业可用菜单中的权限，不能突破企业功能授权 |
| 宿主超管 | `Access.Super` | 来源域为 0 且账号类型为 999。可见全部启用导航，权限取全局菜单的所有非空权限码，导航停用不撤销超管的维护权限。切入企业后仍以原身份操作 |
| 隐含关系 | `Access.Implies` | `*.manage` 隐含同模块 `*.view`；`oa.*`、`file.*`、`user.*` 有显式白名单 |
| 数据范围 | `Access.VisibleOrgs` | 1 全部（返回 `null` 不限）｜2 本组织及以下｜3 仅本组织｜4 仅本人（`IncludesSelf`）｜5 自定义组织（`RoleOrg` 或授权行 `OrgIds`）；按动作合并多个角色 |
| 行级校验 | `Access.CheckRow` | 范围不含该行且非「本人」时拒绝 |
| 跨域访问 | `ApiGuard`、`Access.Require` | 标有 `AllowCrossTenant` 的管理操作要求超管。签名开放接口另按应用域和端点授权执行 |
| 授权上界 | `Access.Grantable` | 超管切入企业给角色授权时仍受目标企业可用菜单限制，不能下放超管专属节点 |
| 授权下放约束 | `RoleService.ValidateRole` | 操作者只能授予自身权限与可见部门范围内的权限与数据范围 |

## 4. 常见注意事项与 `AGENTS.md` 红线关联

开发期以长期扩展性为先，优先成熟主流框架，其次考虑活跃新框架，确无适用开源方案时才手写最小必要部分。新增第三方库前先向负责人说明并取得确认。

1. **禁止外部认证自动开户与自助注册**（`AGENTS.md` 二.3）：代码仅支持「管理员人工开户 + 已绑定身份登录」，新增认证能力时不得引入 `AutoProvision`。
2. **禁止写死业务数据与历史兼容**（二.1）。下拉选项来自字典或业务接口。前端按当前注册路由匹配地址，未匹配时显示缺失页。`tenant_type` 和 `data_scope` 直接使用当前字典标签，不做历史名称替换。
3. **无代码默认值原则**（二.2）：新建表单业务默认值只能来自系统参数或字典 `isDefault=true`，请求不得静默补填。该限制不允许删除数据库内置种子；`sessionStore.ts` 的 `initialStatus`/`initialChoice` 即遵循该规则（无默认项返回 `undefined`）。
4. **行政区划**（二.4）初始为空。企业未自行同步时读取全局区划，使用自身高德 Key 同步后优先采用本企业数据，恢复后重新继承。
5. **桌面与验证进程**（三.2）：默认不操作桌面鼠标、键盘或抢占焦点，不动用户原有浏览器标签页。本机 Visual Studio 已打开且后端代码改动需要重启运行中的后端（如 `5180`）时，已获授权直接通过该窗口重启后端调试会话，随后立即释放窗口控制并清理辅助进程。验证结束须关闭并复核临时标签页，停止额外启动的临时服务并确认端口释放。
6. **Git 纪律**（三.4）：子 Agent 交付后由总控审核范围与差异，定向验收通过且无范围外未审核改动时，按阶段以中文提交并推送到 `origin/main`。
7. **多节点部署必须共享**：Redis 命名空间、`Jwt:Secret`、`Storage:Directory` 下的 `keys` 密钥环，并为每个节点分配不同 `SnowId__WorkerId`；否则会出现会话失效、密文无法解密或发号冲突。
8. **配置来源**。数据库与 Redis 的配置优先级、首次启动和只读预检见[运行配置](../../server/配置迁移对照.md)。

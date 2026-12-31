---
title: 开发与运维：本地环境、构建与定向验收、脱敏配置、部署与工程红线速查
module: foundation.dev-ops
scope: ops
code_paths:
  - server/src/LuXiu.Web.Entry/appsettings.json
  - server/src/LuXiu.Web.Entry/Properties/launchSettings.json
  - server/README.md
  - server/配置迁移对照.md
  - web/public/config/.env
  - web/vite.config.ts
  - ops/
  - AGENTS.md
updated: 2026-12-31
---

# 开发与运维：本地环境、构建与定向验收、脱敏配置、部署与工程红线速查

开发默认后端 `5180`、前端 `5173`，联调测试使用 `8180` 与 `5174`。公共后端监听 `127.0.0.1:9180`。静态站点的对外地址由部署方设置。首次部署从零表专属主库初始化，日常启动按授权检查或同步实体差异。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 公共配置 | `server/src/LuXiu.Web.Entry/appsettings.json`（逐字段中文注释） |
| 本机环境配置（受 Git 忽略、不复制到输出/发布） | `server/src/LuXiu.Web.Entry/appsettings.Development.json`、`appsettings.Testing.json`、`appsettings.Production.json` |
| VS 启动 | `server/src/LuXiu.Web.Entry/Properties/launchSettings.json`（Development） |
| 环境隔离与监听解析 | `server/src/LuXiu.Web.Entry/Infrastructure/HostConfiguration.cs` |
| 启动检查 | `server/src/LuXiu.Core/Infrastructure/{StartupChecks,Bootstrap}.cs`、`server/src/LuXiu.Core/SqlSugar/EntitySchemaSync.cs`、`server/src/LuXiu.Application/Infrastructure/EntitySchemaPlan.cs` |
| 后端说明 | [工程与接口](../../server/README.md)、[配置来源与生效条件](../../server/配置迁移对照.md) |
| 前端运行配置 | `web/public/config/.env`、`.env.dev`、`.env.test`、`.env.prod`；`web/src/config/apiConfigFiles.ts`；`web/vite.config.ts` |
| 前端脚本 | [package.json](../../web/package.json) 定义安装后可运行的开发、测试、构建、预览和契约生成命令，详见[前端手册](../../web/README.md) |
| 发布与验收 | [部署与恢复](../../ops/部署与恢复.md)、[工程对照与验收](../../ops/工程对照与验收.md) |
| 工程红线 | `AGENTS.md` |

## 2. 本地环境与启动方式

### 2.1 端口与环境矩阵（实查 `appsettings*.json` + `web/public/config/.env*`）

| 环境 | 后端监听 | 主库 | Redis 命名空间 | 前端入口 | 前端代理目标 |
| --- | --- | --- | --- | --- | --- |
| Development | `127.0.0.1:5180`（`Server:DevelopmentPort`） | `luxiu_dev` | `luxiu:dev` | `http://127.0.0.1:5173/login`（`DEV_SERVER_PORT=5173`，严格端口） | `API_PROXY_TARGET=http://127.0.0.1:5180` |
| Testing | `127.0.0.1:8180`（`Server:TestingPort`） | `luxiu_test` | `luxiu:test` | `pnpm run dev --mode test` → `5174` | `http://127.0.0.1:8180` |
| Production / 公共默认 | `127.0.0.1:9180`（`Server:Port`） | `luxiu` | `luxiu:prod` | 本机后端允许的站点来源端口为 `5175`，Vite 预览端口为 `4173` | 站点网关转发 `/api`、`/hubs/realtime` |

- Vite 代理规则（`vite.config.ts`）：`^/health/(live|ready)$`、`/api`、`/hubs/realtime`（`ws: true`）。开发与测试服务缺少 `API_PROXY_TARGET` 时拒绝启动。生产模式默认未配置代理，`5175` 需要独立的站点服务。
- 显式 `urls` / `http_ports` / `https_ports` / `ASPNETCORE_URLS` / VS `applicationUrl` 优先于 `Server:Address` + 端口组合。
- 开发与测试启动前，`HostConfiguration.ValidateEnvironmentTargets` 要求**显式**指定主库（`DataSource:Url` 或 `ConnectionStrings:Main`，SQLite 空 Url 除外）与缓存目标（`Redis:Namespace` 或 `Redis:InMemory=true`），防止继承生产目标。

### 2.2 后端启动

从 `server/` 执行。先核实目标库、Redis 命名空间和私有数据根目录。以下示例使用本机开发配置，要求已连接且可写的构建与临时目录。不要将运行密钥环或任何凭据写入构建目录。

```powershell
$build = (Resolve-Path -ErrorAction Stop -LiteralPath (Read-Host '本次开发构建目录')).Path
$env:TEMP = $env:TMP = $env:TMPDIR = (Resolve-Path -ErrorAction Stop -LiteralPath (Read-Host '进程临时目录')).Path
dotnet build .\LuXiu.sln --artifacts-path $build
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$env:DOTNET_ENVIRONMENT = $env:ASPNETCORE_ENVIRONMENT = 'Development'
$entry = Join-Path $build 'bin\LuXiu.Web.Entry\debug\LuXiu.Web.Entry.dll'
dotnet $entry --contentRoot (Resolve-Path .\src\LuXiu.Web.Entry).Path
```

- `SystemSeed` 初次创建宿主品牌、根组织和超管（`tenantId="0"`、`accountType=999`），企业表初始为空。`Bootstrap__Account`、`Bootstrap__RealName`、`Bootstrap__Password` 提供首次身份，重启不会覆盖已存在的账号资料。
- 开发入口包括 [Swagger UI](http://127.0.0.1:5180/swagger)、[Scalar](http://127.0.0.1:5180/scalar)、[OpenAPI JSON](http://127.0.0.1:5180/swagger/v1/swagger.json) 和[综合健康状态](http://127.0.0.1:5180/health)。Scalar 仅在 Development、Testing 注册。
- `POST /api/v1/auth/login` 提交账号或邮箱、密码与相应挑战结果。绑定域名限定企业，统一入口经主库账号目录定位归属。多个归属验密成功后才选企，按返回标志继续 TOTP 验证。拿到正式会话后用 `PUT /api/v1/account/password` 完成首次改密。超管使用 `POST /api/v1/auth/change-tenant` 切企，传 `{"tenantId":"0"}` 返回宿主。详见[认证流程](../modules/iam-and-tenant.md)。

### 2.3 前端启动

在仓库根目录打开另一个终端，按需选择一种前端模式。

```powershell
Set-Location web
pnpm install --frozen-lockfile
pnpm run dev          # 默认 dev 模式，5173
```

测试模式使用 `pnpm run dev --mode test`。前端命令在 `web/` 执行，后端命令在 `server/` 执行。

## 3. 构建与定向验收命令

| 目的 | 命令 | 说明 |
| --- | --- | --- |
| 后端构建 | `dotnet build .\LuXiu.sln --artifacts-path <临时目录>` | 临时产物不污染仓库 |
| 定向验收（默认） | 后端按方法名使用 `dotnet test` 的 `--filter`。前端示例为 `pnpm exec vitest run tests/currentIdentity.test.ts tests/tenantOverrides.test.ts` | 先跑测试模块，再按相同范围做双端实机验证 |
| 后端全量测试 | `dotnet test LuXiu.sln --artifacts-path <临时目录>` | 仅负责人明确要求全量时运行，默认 SQLite + 内存 Redis；真实依赖见下 |
| 真实 MySQL 集成 | 设置 `LUXIU_TEST_MYSQL=1`、`LUXIU_TEST_MYSQL_USER`、`LUXIU_TEST_MYSQL_PASSWORD`（可选 `LUXIU_TEST_MYSQL_PORT`，默认 3306） | 测试自建随机库 `luxiu_test_<32位GUID>`，结束即删 |
| 真实 Redis 集成 | 设置 `LUXIU_TEST_REDIS_PORT=6379` | 命名空间 `luxiu:isolated:<GUID>`，结束即清理 |
| 导出 OpenAPI | 设置 `LUXIU_OPENAPI_OUTPUT` 为已有目录下的 JSON 完整路径，运行 `LoginLogoutAndOpenApi` | `NotificationRulesProtectSecretsAndGovernActualDelivery` 仅在同时使用真实 MySQL、Redis 并指定输出路径时另外写环境证据 |
| 导出错误目录 | 设置 `LUXIU_ERROR_CATALOG_OUTPUT=<文件>` | 以 `error.<CODE>` 为键 |
| 前端全量单测 | `pnpm test`（`vitest run`） | 仅负责人明确要求全量时运行，共 58 个测试文件 |
| 前端类型与词条校验 | `pnpm typecheck` | `node scripts/check_locale_keys.mjs && vue-tsc --noEmit` |
| 前端构建 | `pnpm run typecheck` 通过后执行 `pnpm exec vite build --outDir <隔离目录>` | 与 `pnpm run build` 同样先校验再打包，另行指定输出位置 |
| 契约类型同步 | `pnpm run generate:v1 <openapi.json> [--check]` | 生成/校验 `src/types/v1.generated.ts` |

[空库测试](../../server/tests/LuXiu.Tests/EmptyDatabaseBootstrapTests.cs) 验证主库从零表启动、重复启动和两类企业开户。以下示例按方法名运行，避免漏选分部测试类中的方法。

```powershell
$build = (Resolve-Path -ErrorAction Stop -LiteralPath (Read-Host '本次空库验证构建目录')).Path
$env:TEMP = $env:TMP = $env:TMPDIR = (Resolve-Path -ErrorAction Stop -LiteralPath (Read-Host '进程临时目录')).Path
dotnet test .\LuXiu.sln --artifacts-path $build --filter 'FullyQualifiedName~EmptyDatabaseBootstrapsOnceAndNewCompaniesUseGlobalBaselinesWithoutCopies'
```

## 4. 脱敏配置说明（禁止写入真实凭据）

> 本节仅说明配置键与来源，**不包含任何真实密码、密钥或令牌**；所有敏感值必须通过环境变量或受 Git 忽略的本机环境文件注入。

### 4.1 覆盖顺序

`appsettings.json` → `appsettings.{Environment}.json`（`Development`/`Testing`/`Production`，区分大小写）→ 环境变量（双下划线，如 `DataSource__Password`、`Jwt__Secret`、`Bootstrap__Password`）→ 命令行（`--Server:Port=5181`）。数组按索引合并；显式空字符串会通常覆盖上一层，`Storage:Directory` 则取首个非空配置。修改配置文件后需重启宿主。

### 4.2 公共配置与可选覆盖项

| 键 | 默认值 / 说明 |
| --- | --- |
| `Server:Address` / `Server:Port` / `DevelopmentPort` / `TestingPort` | `127.0.0.1` / `9180` / `5180` / `8180` |
| `Storage:Directory` | `data`（相对路径从程序输出目录解析）；自动创建 `keys`（数据保护密钥环），`files` 首次写入时创建 |
| `Files:Root` / `Files:CleanupIntervalMs` | 空（跟随 `Storage:Directory` 下的 `files`）/ `15000` |
| `RuntimeLog:Scope` / `SpoolDirectory` / `RetryMs` / `ReplayBatchSize` | `prod-db-v2` / 空 / `2000` / `200` |
| `Database:Initialization:*` | `PreviewOnly`、`AutoUpgrade`、`ExitAfterInitialization`、`CreateDatabase`、`InitializeTables`、`InitializeSeedData` 默认全部 `false`；`MaxInitializationTime=10m`、`MaxLockWait=30s` |
| `Database:SqlDiagnostics` | `PrintSqlSummaryToConsole=false`、`LogSlowSql=true`、`SlowSqlThreshold=5s`（只记录操作类别与耗时，不记录 SQL 原文与参数） |
| `Database:StartupCheck` | `CheckTableStructure=true`、`MaxConnectionWait=60s`、`ConnectionRetryInterval=1s`、`MaxStructureCheckTime=60s` |
| `DataSource:DbType` / `Url` / `Username` / `Password` | 公共类型 `0`（MySQL），目标库 `luxiu`，凭据另行注入。其他驱动编号见[配置对照](../../server/配置迁移对照.md) |
| `Redis:Host` / `Port` / `Username` / `Password` / `Timeout` / `ConnectTimeout` / `Namespace` / `InMemory` / `DictionaryCacheSeconds` | 空 / `6379` / 空 / 空 / `3s` / `3s` / `luxiu:prod` / `false` / `60` |
| `Jwt:Secret` | 公共留空；**生产必须注入 ≥32 字符独立随机密钥**，否则拒绝启动；开发/测试缺失时使用进程级随机密钥（重启后需重新登录） |
| `Oidc:TrustedOrigins` / `Authentication:AllowedLdapServers` | OIDC 内网精确 HTTPS 来源数组与 LDAP 服务器端口清单分别配置，互不授权。见[外部认证边界](../modules/iam-and-tenant.md) |
| `Bootstrap:Title` / `Bootstrap:ViceTitle` / `Bootstrap:Watermark` | 首次品牌标题、副标题、水印，分别最多 120、180、120 字符 |
| `Bootstrap:Account` / `Bootstrap:RealName` / `Bootstrap:Password` | 首次宿主账号、姓名、口令。公共口令为空，首次创建前安全注入 |
| `SnowId:WorkerId` / `WorkerIdBitLength` / `SeqBitLength` / `WorkerPrefix` | `1` / `6` / `6` / `snowid`（多节点必须不同节点号并共享前缀与位分配） |
| `Amap:BaseUrl` / `IntervalMs` / `TimeoutSeconds` | `https://restapi.amap.com` / `250` / `20`（Key 存系统参数 `region.amap_key`，不写配置文件） |
| `Codegen:Enabled` | `false`（生产即使覆盖为 true 也拒绝） |
| `Memberships` | 可选的普通用户映射，键依次为原账号 ID 和目标企业 ID，值为目标企业账号 ID。超管切企不依赖该映射 |
| `Web:Origins` | 同源代理时可空，跨域填写浏览器实际来源。显式配置的 `Cors:Origins` 数组优先 |
| `Json:TimeZone` / `Localization:CacheSeconds` | `UTC` / `120` |
| `Multipart:MaxFileSize` / `MaxRequestSize` / `FileSizeThreshold` | `1000MB` / `1024MB` / `0` |
| `TaskSchedule:PresenceMs` / `KeyTickMs` / `MisfirePolicy` | `1000` / `15000` / `FIRE_ONCE` |
| `LogArchive:InitialPolicy` | 可选种子设置。首次归档计划读取保留天数与启用标记，初始时刻为 `00:00`。随后由 [Quartz 任务](../modules/ops-and-audit.md)驱动 |
| `Operations:InterfaceFallbackGroup` / `Health:*` | `API` / `DatabaseTimeoutMs=2000`、`RedisTimeoutMs=2000`、`ResultCacheMs=1000` |
| `Tenants:TickMs` / `Notice:TickMs` | `60000` / `1000` |
| `Notifications:DeferredCheckMinutes` / `ChannelTimeoutMs` / `RealtimeTimeoutMs` | `5` / `8000` / `3000` |
| `Serilog:FileSizeLimit` / `RetentionDays` / `MinimumLevel` | `32MB` / `14` / `Information`（`Microsoft.AspNetCore=Warning`） |
| `AllowedHosts` | `*`（生产建议改为分号分隔的实际域名，含租户白标域名） |
| `Ai:Enabled` / `Mqtt:Enabled` | 均默认关闭。模型接入需提供 `IChatClient`，MQTT 需配置可达的 Broker，默认采用 TLS 和端口 8883。网络和身份要求见[配置对照](../../server/配置迁移对照.md) |

### 4.3 初始化开关

下表对应 `Database:Initialization`。本机三份环境配置均独立于正式发布包。

| 来源 | AutoUpgrade | CreateDatabase | InitializeTables | InitializeSeedData |
| --- | --- | --- | --- | --- |
| 公共配置 | 关 | 关 | 关 | 关 |
| 本机 Development、Testing | 开 | 开 | 开 | 开 |
| 本机 Production | 关 | 关 | 开 | 开 |

`StartupChecks` 仅在 `AutoUpgrade=true` 且 `PreviewOnly=false` 时允许常规启动写入。`CreateDatabase` 控制缺失的 MySQL 主库创建，结构和种子还须分别开启。`ExitAfterInitialization` 只决定是否退出。`PreviewOnly=true` 只检查结构并退出，零表库出现缺表冲突属于预期。独立库开户由置备流程单独建库建表。

`Bootstrap.Initialize` 取得分布式锁后处理主库 71 张表，按 `SeedOrder` 依次执行 11 个主库种子模块（含 3 个单表种子），再处理启用且未到期的独立企业库各 61 张业务表。每个物理库还单独检查 [CAP 消息存储](../../server/src/LuXiu.Core/EventBus/CapDatabases.cs)。表、列、索引、MySQL 物理列注释和 CAP 存储均匹配时再次启动不执行 DDL。见[后端与数据](./backend-and-data.md)。

新企业只创建所需的业务记录，不复制全局配置。首次启动核对 5 条通知规则和 20 份模板。分别在共享、独立企业验证规则继承、覆盖与恢复，确认任何企业都不会继承宿主 Webhook 地址或开关。调用方式见[12 个恢复接口](api-and-errors.md)，启动与运行期配置见[配置对照](../../server/配置迁移对照.md)。

### 4.4 数据目录与多节点

开发、测试、生产分别指定独立的 `Storage:Directory` 和 `RuntimeLog:Scope`。服务运行数据与构建产物分开放置，持久化目录必须限制访问权限。首次启动开启种子写入时，[Bootstrap](../../server/src/LuXiu.Core/Infrastructure/Bootstrap.cs) 在主库补齐 `sys_account_directory`，按宿主、有效共享企业和独立企业分别核对。

本地文件默认位于数据根的 `files`，密钥环在 `keys`，运行日志暂存默认在 `runtime-logs`。多节点共享密钥环、本地文件卷、Redis 命名空间和同一套云存储配置。Redis 同时承载 FusionCache 二级缓存与背板、分布式锁、CAP 消息传输等。切换数据库时核对 `RuntimeLog:Scope` 与补写目录。恢复时密钥环、物理库和对象文件须属于同一批次。

### 4.5 健康检查与生产拓扑

| 端点 | 用途 |
| --- | --- |
| `GET /health` | 综合健康状态。由 [HealthProbeService](../../server/src/LuXiu.Core/Modules/Operations/Services/HealthProbeService.cs) 汇总 ASP.NET Core Health Checks 结果 |
| `GET /health/live` | 存活探测 |
| `GET /health/ready` | 主库与 Redis 均可用才就绪，依赖不可用返回 503。HybridCache 仅在本节点缓存综合结果，`Operations:Health:ResultCacheMs=0` 时逐次探测 |

生产建议由前端站点将 `/api/` 与 `/hubs/` 反向代理到 `http://127.0.0.1:9180`（WebSocket 需转发）；浏览器同源访问时 `Web:Origins` 保持空值，跨域直连时只填浏览器实际使用的完整来源。发信链接由当前租户参数 `web.public_origin` 单独控制。

## 5. 发布、恢复与验收入口

- 发布前按[配置对照](../../server/配置迁移对照.md)复核服务端内容根、浏览器公开配置与首次初始化变量。
- [部署与恢复](../../ops/部署与恢复.md)列出空库初始化命令、结构预检、代理验证、备份范围和恢复顺序。
- [工程对照与验收](../../ops/工程对照与验收.md)列出零表启动、切换身份、两种企业隔离、覆盖恢复和双端联调检查点。

## 6. `AGENTS.md` 工程红线速查

| 编号 | 红线 | 落地要点 |
| --- | --- | --- |
| 零.1 | 架构与选型 | 开发期按长期扩展需要选择架构、框架和设计体系，不因改动量或重构成本保留历史包袱。优先复用成熟、活跃、可离线使用的主流方案，引入新库前须向负责人说明并取得确认。 |
| 零.2 | 改动范围 | 仅改任务清单内的功能，保留既有布局、配色、壳层、分栏和内置业务种子。改动工程规则须逐条明示 |
| 零.3 | 后端模块边界 | `Api/` 只调用服务。`Services/` 负责业务编排和本模块数据读写，`Domain/` 不依赖数据库、IO 或 HTTP。跨模块使用公开服务、Core 抽象或事件总线 |
| 零.4 | 十域对应与命名 | [前后端目录](architecture.md)同名对应。后端控制器、服务、规则、实体、枚举、DTO 分层并统一命名。前端按需使用 `pages/`、`components/`、`composables/`、`api/`、`model/`、`styles/` 六种子目录，图标放到 `web/src/components/icons/` |
| 一.1 | 严禁手绘业务控件 | 图表/富文本/画布/代码编辑器/拖拽/高亮/清洗一律用成熟库 |
| 一.2 | 组件、样式与按钮 | 统一 TDesign Vue Next + Tailwind CSS v4，禁止引入旧组件和零散自制样式。采用 4px 间距栅格和 `400/500/600/700` 字重。业务按钮优先 `<t-button>`，语义匹配的图标与文字间距 4px |
| 一.3 | 纯离线图标（0 外网请求） | `tdesign-icons-vue-next` 与 5 套离线 Iconify 图标包 + `web/src/assets/icons/custom/`；禁止手写业务 `<svg>` |
| 一.4 | 列表、弹窗与分页 | 数据列表使用 `ListPagination` 贴底，内容区内部滚动。OA 发起申请等分组入口卡片展示全部匹配项，不加底部分页，超大图标集合可按需分页。弹窗内分页记录使用紧凑 TDesign 表格、限高内滚和贴底分页。桌面与 390×844 手机不得整页横向溢出或裁切按钮 |
| 一.5 | 默认按钮常显置灰 + 子页签分层 | 未满足条件用 `disabled` 常显；子页签紧跟 `<h1>`（`margin-inline-end: auto`），`.heading-actions` 只放跨子页签公共按钮，子页签私有按钮放工具栏最右侧 |
| 一.6 | 24 栅格表单与正向时间轴 | 设计器画布 / 预览弹窗 / 发起弹窗 / 详情弹窗栅格 100% 一致；审批流转记录正向时间顺序 |
| 一.7 | 严禁裸露雪花 ID 与内部枚举码 | 关联对象与状态一律映射为可读中英文名称；QA 必查 |
| 二.1 | 禁止写死业务数据与历史兼容 | 下拉选项来自字典或后端接口 |
| 二.1 | 零表空库与自动同步 | 先更新实体和种子源，从零表主库首次启动。宿主超管与真实企业分开。共享库、独立库开户均不复制基线。核验全局变更、企业增量、恢复默认与提交后缓存失效。禁止手写版本步进或一次性过渡脚本 |
| 二.2 | 表单和请求缺省 | 默认值只来自系统参数或字典 `isDefault=true`。必填字段严格校验，非必填清空即空。保留内置业务种子，编辑时回显现有记录和继承的有效值 |
| 二.3 | 账号与认证边界 | 无外部认证自动开户、无自助注册；外部身份与站内账号 1:1 绑定；`auth.session_limit` 初值 0 |
| 二.4 | 行政区划 | 空库无区划。按高德 `level` 映射 1–4 级，企业没有本地记录时使用全局数据，独立同步后整套使用本域区划 |
| 三.1 | 双语零差异 | `localeTexts.ts`、`englishFallbacks.ts`、`InterfaceTexts.json` 100% 同集一致、零重复、零首尾空白 |
| 三.2 | 桌面与调试授权 | 默认不操作桌面鼠标、键盘或抢占焦点，不动用户原有浏览器标签页。本机 Visual Studio 已打开且后端代码改动需要重启运行中的后端（如 `5180`）时，已获授权直接通过该窗口重启后端调试会话，随后立即释放窗口控制并清理辅助进程。后端构建、定向测试与 OpenAPI 导出在隔离环境后台执行。 |
| 三.3 | 验收范围与顺序 | 默认只验收改动涉及的模块与关联链路。先跑完对应的前后端测试模块，再直接复用运行中的真实前后端服务，在 Chrome 可见临时标签页联调主流程、次级弹窗与表格，核对选项的网络请求来源、桌面和 390×844 手机视口。范围内全部红线必查。仅负责人明确要求“全量”时才执行全量测试或全量实机联调。结束或中止时关闭并复核临时页，停止额外启动的临时服务并确认端口释放。 |
| 三.3 | [默认验收门禁与知识库维护](../../AGENTS.md) | 功能、回归都须检查主流程以及次级弹窗、表格、历史详情和缺名称场景，禁止裸 ID 或内部码。核对下拉动态来源、未保存空态、必填拦截、按钮常显、页签分层、弹窗内滚与贴底分页、桌面和 390×844 零溢出零裁切、三端双语。高频项优先自动化，漏检即不通过。 |
| 三.3 | 实机记录与项目同步 | 自动化测试使用隔离环境。实机联调直接在开发库完成新增、编辑和审批，保留业务数据与审计记录。禁止跳过写入或另建临时库替代实机联调，名称与编码不得带“测试”“test”等标记。代码、依赖、架构或目录变化时核对[根说明](../../README.md)、[前端说明](../../web/README.md)、[后端说明](../../server/README.md)与知识库，总控即时记录负责人明确的长期要求 |
| 三.3 | 滚动与表单实测 | 无弹窗时确认桌面 `.workspace-main` 未锁为 `overflow: hidden`，把超屏页面实际滚到最底。开关弹窗后复查滚动恢复，弹窗和大画布不得有并排双纵向滚动条。检查下拉面板与输入框等宽齐边、长文本不截断、首错可见且聚焦、控件与多行提示互不重叠 |
| 三.3 | 视觉与交互实测 | 核对标题与数值、标签左右对齐并留出间距。悬停、聚焦和激活态无尖角灰块或单侧红线，菜单图标无默认白纸。展开折叠、弹层、弹窗、分段滑块、明暗切换连续平滑。排查 `.ring` 等与 Tailwind 冲突的业务类名。接口成功不能代替这些检查 |
| 三.4 | Git 纪律 | 子 Agent 交由总控核查。每个独立阶段在差异审核与定向验收通过、没有范围外未审核改动后，由总控用中文提交并推送 `origin/main`。未满足条件不得提交或推送 |

## 7. 常见注意事项

1. **不要把真实凭据写入任何文档、源码或日志**：数据库口令、Redis 口令、`Jwt:Secret`、`Bootstrap:Password`、高德 Key、SMTP 口令、OA 回调密钥均属敏感值，文档中一律脱敏描述。
2. **本机环境文件**。三个环境文件由 Git 忽略，`LuXiu.Web.Entry.csproj` 将它们的 `CopyToOutputDirectory` 与 `CopyToPublishDirectory` 设为 `Never`。发布前另行配置运行目标。
3. **构建与验证**。产物使用 `--artifacts-path` 隔离，验证结束核查临时服务端口已释放、临时标签页已关闭。
4. **生产前置检查清单**：专属空库、隔离 Redis 命名空间、共享密钥环、`Jwt__Secret`（≥32 字符）、各节点 `SnowId__WorkerId`、`Web__Origins`、`web.public_origin`、SMTP 发件信息、初始超管口令交接方式。
5. **恢复准备**。同步备份主库、各独立库、CAP 存储与消费凭据、归档数据、密钥环、原存储的本地及云端对象和运行日志暂存目录。恢复前核实数据批次与工作域，恢复后核对消息积压、审批书签和 Quartz 计划。

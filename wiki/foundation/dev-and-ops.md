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
updated: 2026-12-30
---

# 开发与运维：本地环境、构建与定向验收、脱敏配置、部署与工程红线速查

**一句话结论**：开发态后端 `127.0.0.1:5180` + 前端 `127.0.0.1:5173`（Vite 同源代理 `/api`、`/hubs/realtime`），测试态 `8180` / `5174`，生产态后端 `9180` + 前端静态站点 `5175`；配置一律「公共文件 → 环境文件 → 双下划线环境变量 → 命令行」覆盖，敏感值只走环境变量或受忽略的本机文件，文档与日志一律脱敏。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 公共配置 | `server/src/LuXiu.Web.Entry/appsettings.json`（逐字段中文注释） |
| 本机环境配置（受 Git 忽略、不复制到输出/发布） | `server/src/LuXiu.Web.Entry/appsettings.Development.json`、`appsettings.Testing.json`、`appsettings.Production.json` |
| VS 启动 | `server/src/LuXiu.Web.Entry/Properties/launchSettings.json`（Development） |
| 环境隔离与监听解析 | `server/src/LuXiu.Web.Entry/Infrastructure/HostConfiguration.cs` |
| 启动检查 | `server/src/LuXiu.Core/Infrastructure/StartupChecks.cs`、`Bootstrap.cs`、`SqlSugar/Migrations/SchemaMigrationRunner.cs` |
| 后端权威说明 | `server/README.md`；Java → .NET 配置对照见 `server/配置迁移对照.md` |
| 前端运行配置 | `web/public/config/.env`、`.env.dev`、`.env.test`、`.env.prod`；`web/src/config/apiConfigFiles.ts`；`web/vite.config.ts` |
| 前端脚本 | `web/package.json`（`dev`/`test`/`typecheck`/`build`/`preview`/`generate:v1`/`generate:employee-api`/`generate:business-api`） |
| 部署与验收文档 | `ops/部署与恢复.md`、`ops/工程对照与验收.md`（**主体为旧 Java 工程**，见第 5 节） |
| 工程红线 | `AGENTS.md` |

## 2. 本地环境与启动方式

### 2.1 端口与环境矩阵（实查 `appsettings*.json` + `web/public/config/.env*`）

| 环境 | 后端监听 | 主库 | Redis 命名空间 | 前端入口 | 前端代理目标 |
| --- | --- | --- | --- | --- | --- |
| Development | `127.0.0.1:5180`（`Server:DevelopmentPort`） | `luxiu_dev` | `luxiu:dev` | `http://127.0.0.1:5173/login`（`DEV_SERVER_PORT=5173`，严格端口） | `API_PROXY_TARGET=http://127.0.0.1:5180` |
| Testing | `127.0.0.1:8180`（`Server:TestingPort`） | `luxiu_test` | `luxiu:test` | `pnpm run dev --mode test` → `5174` | `http://127.0.0.1:8180` |
| Production / 公共默认 | `127.0.0.1:9180`（`Server:Port`） | `luxiu` | `luxiu:prod` | 静态站点 `5175`（`PREVIEW_SERVER_PORT=4173` 仅本地预览） | 由站点网关转发 `/api`、`/hubs` |

- Vite 代理规则（`vite.config.ts`）：`^/health/(live|ready)$`、`/api`、`/hubs/realtime`（`ws: true`）；非 `prod` 模式缺少 `API_PROXY_TARGET` 直接报错。
- 显式 `urls` / `http_ports` / `https_ports` / `ASPNETCORE_URLS` / VS `applicationUrl` 优先于 `Server:Address` + 端口组合。
- 开发与测试启动前，`HostConfiguration.ValidateEnvironmentTargets` 要求**显式**指定主库（`DataSource:Url` 或 `ConnectionStrings:Main`，SQLite 空 Url 除外）与缓存目标（`Redis:Namespace` 或 `Redis:InMemory=true`），防止继承生产目标。

### 2.2 后端启动（PowerShell 示例，命令取自 `server/README.md`）

```powershell
$work = 'E:\CodexTempProjects\scratch\LuXiu\dotnet-phase2\local'
New-Item -ItemType Directory -Force -Path $work | Out-Null
$env:TMP = $env:TEMP = $work
dotnet build .\LuXiu.sln --artifacts-path "$work\artifacts"
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Storage__Directory = "$work\data"
$entry = "$work\artifacts\bin\LuXiu.Web.Entry\debug"
dotnet "$entry\LuXiu.Web.Entry.dll" --contentRoot (Resolve-Path .\src\LuXiu.Web.Entry).Path
```

- 平台租户固定为 `100000000000000`；首次创建平台超管用 `Bootstrap__Account`、`Bootstrap__RealName`、`Bootstrap__Password`（平台租户已存在时不会重命名账号、改名或重置密码）。
- 常用地址：Swagger UI `http://127.0.0.1:5180/swagger`、OpenAPI `http://127.0.0.1:5180/swagger/v1/swagger.json`、健康检查 `http://127.0.0.1:5180/health`。
- 登录示例：`POST /api/v1/auth/login` 提交 `account`、`password`、开启验证码时的 `captchaId`/`captchaCode` 及可选 `tenantId`；首次设密 `PUT /api/v1/account/password`；切租户 `POST /api/v1/auth/change-tenant`。

### 2.3 前端启动

```powershell
Set-Location web
pnpm install          # 或 npm ci（按当前系统安装原生依赖）
pnpm run dev          # 默认 dev 模式，5173
pnpm run dev --mode test   # 测试模式，5174
```

## 3. 构建与定向验收命令

| 目的 | 命令 | 说明 |
| --- | --- | --- |
| 后端构建 | `dotnet build .\LuXiu.sln --artifacts-path <临时目录>` | 临时产物不污染仓库 |
| 定向验收（默认） | 后端 `dotnet test LuXiu.sln --filter FullyQualifiedName~ExistingTenantUpgradesAllDictionariesAndRefreshesCachedOptions --artifacts-path <临时目录>`，前端 `pnpm exec vitest run tests/adaptiveControls.test.ts` | 示例分别针对字典升级和弹窗表格。按改动选择对应测试及关联链路，再复用或启动真实服务联调 |
| 后端全量测试 | `dotnet test LuXiu.sln --artifacts-path <临时目录>` | 仅负责人明确要求全量时运行，默认 SQLite + 内存 Redis；真实依赖见下 |
| 真实 MySQL 集成 | 设置 `LUXIU_TEST_MYSQL=1`、`LUXIU_TEST_MYSQL_USER`、`LUXIU_TEST_MYSQL_PASSWORD`（可选 `LUXIU_TEST_MYSQL_PORT`，默认 3306） | 测试自建随机库 `luxiu_test_<32位GUID>`，结束即删 |
| 真实 Redis 集成 | 设置 `LUXIU_TEST_REDIS_PORT=6379` | 命名空间 `luxiu:isolated:<GUID>`，结束即清理 |
| 导出 OpenAPI | 设置 `LUXIU_OPENAPI_OUTPUT=<已有目录下的 JSON 完整路径>` | 同时产出 `environment-1.json` / `environment-2.json`（共享库 / 独立库验收环境） |
| 导出错误目录 | 设置 `LUXIU_ERROR_CATALOG_OUTPUT=<文件>` | 以 `error.<CODE>` 为键 |
| 前端全量单测 | `pnpm test`（`vitest run`） | 仅负责人明确要求全量时运行，覆盖 52 个测试文件 |
| 前端类型与词条校验 | `pnpm typecheck` | `node scripts/check_locale_keys.mjs && vue-tsc --noEmit` |
| 前端构建 | `pnpm build` | 先 typecheck 再 `vite build` |
| 契约类型同步 | `pnpm run generate:v1 <openapi.json> [--check]` | 生成/校验 `src/types/v1.generated.ts` |
| 遗留脚本（勿用于当前契约） | `pnpm run generate:employee-api`、`pnpm run generate:business-api` | 仍指向旧 Springdoc 路径 |

种子变更可在 `server/` 下定向运行[空库初始化与数据集升级测试](../../server/tests/LuXiu.Tests/EmptyDatabaseBootstrapTests.cs)。两项用例都属于 `ApiTests`，按方法名筛选。将 `<临时目录>` 替换为隔离构建目录，其他种子变更还需选跑对应模块的升级测试。

```powershell
dotnet test LuXiu.sln --filter "FullyQualifiedName~EmptyDatabaseBootstrapsPlatformAndBothTenantKindsWithoutRestartWrites|FullyQualifiedName~DatasetSeedRepairsOnlyOriginalColumnsInExistingStores" --artifacts-path "<临时目录>"
```

## 4. 脱敏配置说明（禁止写入真实凭据）

> 本节仅说明配置键与来源，**不包含任何真实密码、密钥或令牌**；所有敏感值必须通过环境变量或受 Git 忽略的本机环境文件注入。

### 4.1 覆盖顺序

`appsettings.json` → `appsettings.{Environment}.json`（`Development`/`Testing`/`Production`，区分大小写）→ 环境变量（双下划线，如 `DataSource__Password`、`Jwt__Secret`、`Bootstrap__Password`）→ 命令行（`--Server:Port=5181`）。数组按索引合并；显式空字符串会覆盖上一层；修改配置文件后需重启宿主。

### 4.2 关键配置键（公共文件实查）

| 键 | 默认值 / 说明 |
| --- | --- |
| `Server:Address` / `Server:Port` / `DevelopmentPort` / `TestingPort` | `127.0.0.1` / `9180` / `5180` / `8180` |
| `Storage:Directory` | `data`（相对路径从程序输出目录解析）；自动创建 `keys`（数据保护密钥环），`files` 首次写入时创建 |
| `Files:Root` / `Files:CleanupIntervalMs` | 空（跟随 `Storage.Directory/files`）/ `15000` |
| `RuntimeLog:Scope` / `SpoolDirectory` / `RetryMs` / `ReplayBatchSize` | `prod-db-v2` / 空 / `2000` / `200` |
| `Database:Initialization:*` | `PreviewOnly`、`AutoUpgrade`、`ExitAfterInitialization`、`CreateDatabase`、`InitializeTables`、`InitializeSeedData` 默认全部 `false`；`MaxInitializationTime=10m`、`MaxLockWait=30s` |
| `Database:SqlDiagnostics` | `PrintSqlSummaryToConsole=false`、`LogSlowSql=true`、`SlowSqlThreshold=5s`（只记录操作类别与耗时，不记录 SQL 原文与参数） |
| `Database:StartupCheck` | `CheckTableStructure=true`、`MaxConnectionWait=60s`、`ConnectionRetryInterval=1s`、`MaxStructureCheckTime=60s` |
| `DataSource:DbType` / `Url` / `Username` / `Password` | `0`（MySQL）/ 公共示例 `Server=127.0.0.1;Port=3306;Database=luxiu;CharSet=utf8mb4;` / 空 / 空（**生产用环境变量注入**）；公共文件另附 1–4（SQL Server / SQLite / Oracle / PostgreSQL）注释示例 |
| `Redis:Host` / `Port` / `Username` / `Password` / `Timeout` / `ConnectTimeout` / `Namespace` / `InMemory` / `DictionaryCacheSeconds` | 空 / `6379` / 空 / 空 / `3s` / `3s` / `luxiu:prod` / `false` / `60` |
| `Jwt:Secret` | 公共留空；**生产必须注入 ≥32 字符独立随机密钥**，否则拒绝启动；开发/测试缺失时使用进程级随机密钥（重启后需重新登录） |
| `Bootstrap:PlatformName` / `PlatformTitle` / `Account` / `RealName` / `Password` | `LuXiu 平台` / `LuXiu 企业管理平台` / `luxiuadmin` / `超级管理员` / 空（首次创建时由开发配置或 `Bootstrap__Password` 提供） |
| `SnowId:WorkerId` / `WorkerIdBitLength` / `SeqBitLength` / `WorkerPrefix` | `1` / `6` / `6` / `snowid`（多节点必须不同节点号并共享前缀与位分配） |
| `Amap:BaseUrl` / `IntervalMs` / `TimeoutSeconds` | `https://restapi.amap.com` / `250` / `20`（Key 存系统参数 `region.amap_key`，不写配置文件） |
| `Codegen:Enabled` | `false`（生产即使覆盖为 true 也拒绝） |
| `Memberships` | `{}`（`{原用户ID: {目标租户ID: 目标用户ID}}`，授予切换身份能力，需核实三方 ID） |
| `Web:Origins` | 空（同源反代）；跨域时填浏览器实际来源，旧 `Cors__Origins` 数组优先 |
| `Json:TimeZone` / `Localization:CacheSeconds` | `UTC` / `120` |
| `Multipart:MaxFileSize` / `MaxRequestSize` / `FileSizeThreshold` | `1000MB` / `1024MB` / `0` |
| `TaskSchedule:PresenceMs` / `KeyTickMs` / `MisfirePolicy` | `1000` / `15000` / `FIRE_ONCE` |
| `LogArchive:CheckIntervalMs` | `30000` |
| `Operations:InterfaceFallbackGroup` / `Health:*` | `API` / `DatabaseTimeoutMs=2000`、`RedisTimeoutMs=2000`、`ResultCacheMs=1000` |
| `Tenants:TickMs` / `Notice:TickMs` | `60000` / `1000` |
| `Notifications:DeferredCheckMinutes` / `ChannelTimeoutMs` / `RealtimeTimeoutMs` | `5` / `8000` / `3000` |
| `Serilog:FileSizeLimit` / `RetentionDays` / `MinimumLevel` | `32MB` / `14` / `Information`（`Microsoft.AspNetCore=Warning`） |
| `AllowedHosts` | `*`（生产建议改为分号分隔的实际域名，含租户白标域名） |

### 4.3 环境初始化授权（`Database:Initialization`）

| 环境 | 授权（`server/README.md` + `配置迁移对照.md`） |
| --- | --- |
| Development | `AutoUpgrade`、`CreateDatabase`、`InitializeTables`、`InitializeSeedData` 全开（可临时 `--Database:Initialization:AutoUpgrade=false` 关闭） |
| Testing / 公共 | 四项写入许可默认全关（集成测试宿主自行显式授权） |
| Production | 仅 `InitializeTables` + `InitializeSeedData`；首次部署先建专属空库，再以一次性维护进程追加 `--Database:Initialization:ExitAfterInitialization=true`（可先 `PreviewOnly=true` 只读预检），成功后去掉参数正常启动 |

### 4.4 数据目录与多节点

| 环境 | 数据根目录（`server/README.md`） | 运行日志作用域 |
| --- | --- | --- |
| 开发 | `E:/LuXiuData/dev` | `dev-db-v3` |
| 测试 | `E:/CodexTempProjects/scratch/LuXiu/test` | `test-db-v2` |
| 生产模式联调 | `E:/LuXiuData/prod` | `prod-db-v2` |

每个环境根目录下分别放置 `keys`、`files`、`runtime-logs`、`mail`。多节点必须共享数据保护密钥环、文件根目录与 Redis 命名空间；更换物理库时同步更换 `RuntimeLog:Scope` 与日志目录。旧实例升级前若原使用输出目录下的 `data/keys`，须把 `Storage__Directory` 指回原数据根目录，否则旧密文无法解密。

### 4.5 健康检查与生产拓扑

| 端点 | 用途 |
| --- | --- |
| `GET /health` | 综合健康（保持原响应） |
| `GET /health/live` | 存活探测 |
| `GET /health/ready` | 就绪探测：检查主库与缓存，依赖不可用返回 503；结果按 `Operations:Health:ResultCacheMs` 缓存 |

生产建议由前端站点将 `/api/` 与 `/hubs/` 反向代理到 `http://127.0.0.1:9180`（WebSocket 需转发）；浏览器同源访问时 `Web:Origins` 保持空值，跨域直连时只填浏览器实际使用的完整来源。发信链接由当前租户参数 `web.public_origin` 单独控制。

## 5. `ops/` 目录现状（务必注意）

| 文件 | 实查结论 |
| --- | --- |
| `ops/部署与恢复.md` | 开头即给出现版入口，另有开发配置与 5175 → 9180 代理说明。Maven、Spring Boot、旧 YAML、JAR 与旧数据库脚本只适用于历史 Java 部署 |
| `ops/工程对照与验收.md` | 开头指向 .NET 验收方法。其后的 Java 历史断言数、表数和 Springdoc 契约数不作现版证据 |

结论：当前部署、配置与验收以 `server/README.md`、`server/配置迁移对照.md` 与本知识库为准；引用 `ops/` 内容前必须确认段落是否属于旧 Java 体系。

## 6. `AGENTS.md` 工程红线速查

| 编号 | 红线 | 落地要点 |
| --- | --- | --- |
| 零.1 | 架构与选型 | 开发期按长期扩展需要选择架构、框架和设计体系，不因改动量或重构成本保留历史包袱。优先复用成熟、活跃、可离线使用的主流方案，引入新库前须向负责人说明并取得确认。 |
| 一.1 | 严禁手绘业务控件 | 图表/富文本/画布/代码编辑器/拖拽/高亮/清洗一律用成熟库 |
| 一.2 | 组件、样式与按钮 | 统一 TDesign Vue Next + Tailwind CSS v4，禁止引入旧组件和零散自制样式。采用 4px 间距栅格和 `400/500/600/700` 字重。业务按钮优先 `<t-button>`，语义匹配的图标与文字间距 4px |
| 一.3 | 纯离线图标（0 外网请求） | `tdesign-icons-vue-next` 与 5 套离线 Iconify 图标包 + `web/src/assets/icons/custom/`；禁止手写业务 `<svg>` |
| 一.4 | 列表、弹窗与分页 | 数据列表使用 `ListPagination` 贴底，内容区内部滚动。OA 发起申请等分组入口卡片展示全部匹配项，不加底部分页，超大图标集合可按需分页。弹窗内分页记录使用紧凑 TDesign 表格、限高内滚和贴底分页。桌面与 390×844 手机不得整页横向溢出或裁切按钮 |
| 一.5 | 默认按钮常显置灰 + 子页签分层 | 未满足条件用 `disabled` 常显；子页签紧跟 `<h1>`（`margin-inline-end: auto`），`.heading-actions` 只放跨子页签公共按钮，子页签私有按钮放工具栏最右侧 |
| 一.6 | 24 栅格表单与正向时间轴 | 设计器画布 / 预览弹窗 / 发起弹窗 / 详情弹窗栅格 100% 一致；审批流转记录正向时间顺序 |
| 一.7 | 严禁裸露雪花 ID 与内部枚举码 | 关联对象与状态一律映射为可读中英文名称；QA 必查 |
| 二.1 | 禁止写死业务数据与历史兼容 | 下拉选项来自字典或后端接口 |
| 二.1 | 空库初始化优先 | 变更架构、表结构、菜单、字典、参数、词条包和业务种子时，先更新初始化逻辑及种子源，确保零表零数据的主库可直接初始化，`TenantSnapshot` 可完成共享库与独立库开户。再验证两类既有企业的幂等升级、自定义项保护和相关缓存刷新。空库与存量升级均须验证 |
| 二.2 | 严格无代码默认值 | 默认值只来自系统参数或字典 `isDefault=true`；必填字段严格校验；非必填清空即空 |
| 二.3 | 账号与认证边界 | 无外部认证自动开户、无自助注册；外部身份与站内账号 1:1 绑定；`auth.session_limit` 初值 0 |
| 二.4 | 行政区划 | 无内置旧区划种子；只读查询 + 高德同步；层级按高德 `level` 映射 1–4 级 |
| 三.1 | 双语零差异 | `localeTexts.ts`、`englishFallbacks.ts`、`InterfaceTexts.json` 100% 同集一致、零重复、零首尾空白 |
| 三.2 | 桌面与调试授权 | 默认不操作桌面鼠标、键盘或抢占焦点，不动用户原有浏览器标签页。本机 Visual Studio 已打开且后端代码改动需要重启运行中的后端（如 `5180`）时，已获授权直接通过该窗口重启后端调试会话，随后立即释放窗口控制并清理辅助进程。后端构建、全量测试与 OpenAPI 导出在隔离环境后台执行。 |
| 三.3 | 验收范围与顺序 | 默认只验收改动涉及的模块与关联链路。先跑完对应的前后端测试模块，再启动或复用真实前后端服务，在 Chrome 可见临时标签页联调主流程、次级弹窗与表格，核对选项的网络请求来源、桌面和 390×844 手机视口。范围内全部红线必查。仅负责人明确要求“全量”时才执行全量测试或全量实机联调。结束或中止时关闭并复核临时页，停止额外启动的临时服务并确认端口释放。 |
| 三.3 | [默认验收门禁与知识库维护](../../AGENTS.md) | 功能、回归都须检查主流程以及次级弹窗、表格、历史详情和缺名称场景，禁止裸 ID 或内部码。核对下拉动态来源、未保存空态、必填拦截、按钮常显、页签分层、弹窗内滚与贴底分页、桌面和 390×844 零溢出零裁切、三端双语。高频项优先自动化，漏检即不通过。每次收口按现行代码与工程铁律同步文档，总控即时记录负责人明确的长期要求 |
| 三.3 | 滚动与表单实测 | 无弹窗时确认桌面 `.workspace-main` 未锁为 `overflow: hidden`，把超屏页面实际滚到最底。开关弹窗后复查滚动恢复，弹窗和大画布不得有并排双纵向滚动条。检查下拉面板与输入框等宽齐边、长文本不截断、首错可见且聚焦、控件与多行提示互不重叠 |
| 三.3 | 视觉与交互实测 | 核对标题与数值、标签左右对齐并留出间距。悬停、聚焦和激活态无尖角灰块或单侧红线，菜单图标无默认白纸。展开折叠、弹层、弹窗、分段滑块、明暗切换连续平滑。排查 `.ring` 等与 Tailwind 冲突的业务类名。接口成功不能代替这些检查 |
| 三.4 | Git 纪律 | 未经负责人明确指示，严禁 `git commit` / `git push` |

## 7. 常见注意事项

1. **不要把真实凭据写入任何文档、源码或日志**：数据库口令、Redis 口令、`Jwt:Secret`、`Bootstrap:Password`、高德 Key、SMTP 口令、OA 回调密钥均属敏感值，文档中一律脱敏描述。
2. **三份本机环境文件不入库、不发布**：`appsettings.Development/Testing/Production.json` 已在 `LuXiu.Web.Entry.csproj` 中标记 `CopyToOutputDirectory=Never`、`CopyToPublishDirectory=Never`，并由根 `.gitignore` 精确忽略；干净检出无需它们即可构建、发布与跑隔离测试。
3. **临时构建产物与验证进程**：`--artifacts-path` 指向仓库外临时目录；验证用的临时标签页与临时服务在结束前必须清理（本知识库编写过程未启动或停止任何服务）。
4. **生产前置检查清单**：专属空库、隔离 Redis 命名空间、共享密钥环、`Jwt__Secret`（≥32 字符）、各节点 `SnowId__WorkerId`、`Web__Origins`、`web.public_origin`、SMTP 发件信息、初始超管口令交接方式。
5. **升级前备份**：账本表 `sys_schema_migration`、密钥环目录、文件根目录与归档表必须一并备份；禁止删改账本强行降级。
6. **Git 纪律**：未经负责人明确指示，禁止 `git commit` / `git push`。

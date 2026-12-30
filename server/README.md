# LuXiu .NET 后端

在 `server/` 使用 .NET SDK 10 和 PowerShell 7。后端由 Core、Application、Web.Entry 三个源工程及 xUnit 集成测试组成。首次启动使用专属零表主库，宿主标识为 `0`，`sys_tenant` 仅存真实企业。

## 技术栈

| 领域 | 选型与版本（见 `Directory.Build.props` 与各 `.csproj`） |
| --- | --- |
| 运行时与框架 | `.NET 10`（`net10.0`、`Nullable=enable`）、`ASP.NET Core Web API`、`System.Text.Json 11.0.1` |
| 数据访问与多库 | `SqlSugarCore 5.1.4.222`（支持 MySQL / SQL Server / SQLite / Oracle / PostgreSQL，反射自动建表与列/索引/注释同步） |
| 缓存与实时通信 | `StackExchange.Redis 3.6.0`、`Microsoft.AspNetCore.SignalR.StackExchangeRedis 10.0.16` |
| 认证、安全与目录 | `Microsoft.AspNetCore.Authentication.JwtBearer 10.0.16`、`System.DirectoryServices.Protocols 11.0.1`（LDAP）、`Microsoft.Bcl.Cryptography 10.0.16`、`zxcvbn-core 7.0.92`、`HtmlSanitizer 11.0.103` |
| 验证码与客户端识别 | `Lazy.Captcha.Core 2.2.11`、`Lazy.SlideCaptcha.Core 2.0.1`、`UAParser 3.1.47`、`IP2Region.Net 3.0.2`（纯离线 IP 地区库） |
| 文档、日志与工具 | `Swashbuckle.AspNetCore 11.0.1`（OpenAPI 3.0.4）、`Serilog.AspNetCore 11.0.1`（Console/File）、`Yitter.IdGenerator 1.0.15`（雪花 ID）、`MiniExcel 2.0.1`、`MailKit 5.2.0`、`AngleSharp 1.11.3`、`Cronos 0.13.0` |
| 自动化测试 | `xUnit 2.9.3`、`Microsoft.AspNetCore.Mvc.Testing 10.0.16`、`Microsoft.NET.Test.Sdk 18.13.0` |

## 后端开发红线（摘要，完整版见 [AGENTS.md](../AGENTS.md)）

1. **严格单向分层**：跨工程 `Web.Entry → Application → Core`；模块内部 `Api/ → Services/ → Domain/ & Entity/`。`Api/` 只注入并调用 `Services/`，严禁注入 `Database` 或直调 `Domain/`；`Domain/` 严禁依赖数据库、IO 或 `HttpResponse`/`HttpContext`。
2. **跨模块边界**：跨模块联动只允许通过公开服务、Core 抽象接口或事件总线，严禁跨模块直接读写对方实体表。
3. **框架优先**：主流成熟开源框架优先 → 新型活跃开源框架次选 → 确无合适开源方案或无法兼得时再薄手写，严禁重复造基础轮子。
4. **自动升级与零拷贝**：严禁手写版本迁移步进列表或迁移账本表；所有改动必须满足全新零表空库直接启动并可用，且严禁删减既有内置业务种子数据。
5. **契约与双语同步**：接口或模型变动必须同步中文 XML 注释并导出 OpenAPI 供前端重生成类型；错误码与界面文本保持三端双语 100% 一致。

## 工程与目录

生产工程保持单向依赖 `LuXiu.Web.Entry → LuXiu.Application → LuXiu.Core`。通用能力和企业业务各自在所属工程中维护完整模块。

| 工程 | 职责与入口 |
| --- | --- |
| `src/LuXiu.Core` | 七个基础模块。`Entity/Base` 与 `Enum` 存放公共基类和通用枚举。`SqlSugar` 负责存储、过滤与模型差异同步，`EventBus` 和 `Locking` 提供事件与锁，`Localization`、`SeedData` 和 `Infrastructure` 提供本地化、基础种子、数据库路由、身份与权限上下文等公共设施 |
| `src/LuXiu.Application` | 协作办理、报表与打印等企业业务。`Infrastructure/BusinessModules.cs` 注册业务服务与基础扩展点，`Infrastructure/EntitySchemaPlan.cs` 从 Core 与 Application 发现主库和独立企业库的实体 |
| `src/LuXiu.Web.Entry` | `Program.cs` 启动宿主，`Infrastructure` 装配依赖、认证、异常处理和 OpenAPI，`Hubs` 提供实时通信。`WebApiRegistration` 通过 `AddApplicationPart` 依次注册 Core 和 Application 的控制器并加载三个源工程的 XML 注释 |
| `tests/LuXiu.Tests` | 领域单测、HTTP 契约、隔离库结构同步与业务回归 |

### 根菜单与模块对照

下表列出 10 个全局菜单分组。工作台 `/home` 和个人账号 `/account` 为顶层入口。分组本身不授予页面或按钮权限。

| 根菜单 | 模块（相对 `src/`） | 页面 |
| --- | --- | --- |
| 系统运营 | `LuXiu.Core/Modules/Tenancy` | 租户管理、租户套餐 |
| 组织与权限 | `LuXiu.Core/Modules/Organization` | 组织架构、岗位管理、角色管理、账号管理 |
| 系统配置 | `LuXiu.Core/Modules/Configuration` | 菜单管理、字典管理、多语言管理、翻译词条、参数配置、品牌设置、行政区划、认证集成 |
| 文件与存储 | `LuXiu.Core/Modules/File` | 对象存储、文件资料 |
| 审计与运维 | `LuXiu.Core/Modules/Operations` | 审计中心、运行日志、运维监控、定时任务、在线用户、缓存监控、接口文档 |
| 开放接口 | `LuXiu.Core/Modules/OpenApi` | 开放应用、调用记录 |
| 开发工具 | `LuXiu.Core/Modules/Devtools` | 代码生成器、表单构建器、图标库 |
| 协作办理 | `LuXiu.Application/Modules/Collaboration` | 公告管理、站内消息中心、通知规则 |
| 报表与打印 | `LuXiu.Application/Modules/Reporting` | 数据集目录、统计报表、打印模板 |
| OA 审批 | `LuXiu.Application/Modules/Oa` | 发起申请、我的申请、审批中心、流程管理 |

主库保存系统品牌、宿主超管（`AccountType=999`）和全局定义。`MenuSeed` 生成 93 个稳定节点，含 10 个分组、40 个带图标的路由及 43 个按钮。系统运营分组、企业管理、套餐、菜单管理及其专属按钮标记 `superAdminOnly`。系统运营权限码为 `system.tenants.*` 和 `system.packages.*`，全局菜单由超管维护。

企业管理员（`888`）按企业授权取可用节点，普通账号按有效角色菜单与企业授权取交集。超管保留全局管理权限，切入企业后，企业可授予菜单和可翻译菜单仍受目标企业授权约束。详见[身份与租户](../wiki/modules/iam-and-tenant.md)。

### 新增模块

1. 通用能力放入 `src/LuXiu.Core/Modules/`。OA、HR、CRM 等企业业务直接在 `src/LuXiu.Application/Modules/` 下与 `Collaboration`、`Reporting` 并列。两层使用相同结构。

    ```text
    Modules/<模块>/
    ├── Api/       HTTP 控制器和路由（仅注入并调用 Services/，严禁直调 Domain/ 或注入 Database）
    ├── Domain/    纯业务规则与状态机（严禁依赖数据库、IO 或 HttpResponse/HttpContext）
    ├── Dto/       请求和响应模型
    ├── Entity/    模块所属的数据表实体
    ├── Enum/      有专属枚举时创建
    └── Services/  应用服务、事件处理器和任务调度（唯一调用 Domain/ 与读写本模块 Entity/）
    ```

2. 模块内部严格单向调用：`Api/ → Services/ → Domain/ & Entity/`。控制器继承 `Api`，声明路由与 `RequirePermission`，仅负责参数绑定、鉴权与转调 `Services/`。基础服务在宿主 `Infrastructure/ServiceRegistration.cs` 注册，业务服务在 `BusinessModules` 注册。基础层调用上层业务时，在 Core 定义接口，由 Application 提供实现。例如 `INoticeSchedule` 对接预约公告，`IFileReference` 对接公告附件。开放组织和用户读接口归 OpenApi，`POST /api/v1/open/notices` 归 Collaboration。
3. 租户实体实现 `ITenantIdFilter`，经 `Access.Current` 访问。全局可编辑实体继承 `EntityBase`。新实体声明 `[SugarTable]`，单表种子实现 [ISqlSugarEntitySeedData<T>](src/LuXiu.Core/SeedData/ISqlSugarEntitySeedData.cs) 的 `HasData`，多表种子实现 [IModuleSeed](src/LuXiu.Core/SeedData/SeedOrder.cs) 的 `Apply`，均用 `[SeedOrder]` 指定顺序。新增页面在 `MenuSeed` 定义路由、图标和权限，并补齐分组映射。
4. 在 `ErrorCodes`、`ErrorCatalog` 登记语义码、HTTP 状态和中英文模板，动态参数用 `Fault.Details`。公开类型、字段和方法使用中文 XML 文档。验收覆盖主库和独立库的空库启动、结构差异同步、越权拒绝和接口回归。
5. 跨模块通过公开服务、Core 抽象接口或 `EventBus` 联动。菜单定义全局共享，企业通过业务翻译维护本企业的显示名称。

## 审计主体与接口文档

`EntityBase` 的 `createdByType` 和 `updatedByType` 由服务端写入。普通用户为 `USER`，系统初始化和任务执行为 `SYSTEM`。开放应用通过认证后，应用层可调用 `Database.SetActor(OpenApiApp)` 标记为 `OPEN_API`。更新时保留创建主体。`sys_audit_log` 继承 `EntityBaseTenantId`。

`OnlineUser` 和 `AuditLog` 均返回只读字段 `browser`、`operatingSystem`、`ipRegion`、`isIntranet`。会话保留登录时的快照，审计记录每次操作的客户端信息。UAParser 读取最长 512 字符的 User-Agent。IP2Region.Net 根据连接地址离线查找地区，回环和内网地址返回 `isIntranet = true` 和 `ipRegion = "内网"`。缺少地址或地址未指定时两者均为 null。客户端信息用于展示，权限校验仍按原始 IP 访问策略执行。

发布包中的 `IP2Region/` 应包含[上游离线数据文件](https://github.com/lionsoul2014/ip2region/tree/master/data) `ip2region_v4.xdb`、`ip2region_v6.xdb` 和许可证。更新时替换 `src/LuXiu.Core/IP2Region/` 内的数据文件并重新发布，运行时不请求外部服务。

宿主使用 Serilog 输出控制台和 `Storage:Directory` 下的 `logs/host-*.json`。按天及单文件大小滚动，`Serilog:FileSizeLimit` 为 32MB，`Serilog:RetentionDays` 为 14 天。`Testing` 环境不启用文件日志。

三个源工程在构建时生成 XML 文档，发布时请保留与程序集同名的 XML 文件。Swagger 在 `/swagger` 展示接口和模型说明，原始文档位于 `/swagger/v1/swagger.json`。新增接口和模型时，请同步填写中文 XML 摘要及字段说明。

`server/src` 共 437 个 C# 文件。63 个控制器源文件合并为 49 个控制器类型，475 个动作方法对应 476 个 HTTP 方法与路径组合。OpenAPI 3.0.4 包含 364 个路径、476 项操作，前端按导出文件重新生成 [v1.generated.ts](../web/src/types/v1.generated.ts)。统计口径与生成命令见[工程对照与验收](../ops/工程对照与验收.md)。

## 领域规则与模型自动同步

包含状态流转、权限边界或口径计算的模块，必须在所属模块的 `Domain/` 中编写纯规则并配独立单测。`Services/` 中的服务负责加载数据、获取时钟、编排事务和处理事件，规则只接收必要的值、快照或集合，严禁在 `Domain/` 中依赖数据库、IO 或 `HttpResponse`/`HttpContext`。示例见 `NoticeFlow`、`ExpiryCalendar`、`DictionaryRules` 和 `OrganizationRules`。控制器与后台任务统一经由 `Services/` 复用同一套领域规则，禁止 `Api/` 控制器绕过 `Services/` 直调 `Domain/`。

启动期间持有 `schema:bootstrap` 分布式锁。[EntitySchemaPlan](src/LuXiu.Application/Infrastructure/EntitySchemaPlan.cs) 实现 `ISchemaPlan`，自动发现 Core 与 Application 中非抽象的 `[SugarTable]` 实体。主库同步全部 70 表，启用且未到期的独立企业库同步实现 `ITenantIdFilter` 的 61 表。共享库按企业过滤。独立库开户、重新启用或到期后续期时也会核验结构。

[EntitySchemaSync](src/LuXiu.Core/SqlSugar/EntitySchemaSync.cs) 比较物理表、列定义和声明的索引，仅处理存在差异的实体。支持补表、补列、扩大长度、调整类型和可空性、补索引。保留额外表列，`GET /api/v1/operations/schema/tables` 结构浏览仍可检查物理列。预检或只读检查发现缺项时抛出 `MIGRATION_CONFLICT`，详情含 `table`、`kind`、`name`。

MySQL 同时核对实体声明的非空列注释。仅注释不一致时，预检报告 `kind=columnComment`。启用 `AutoUpgrade` 与 `InitializeTables` 且关闭 `PreviewOnly` 后，启动时沿用现有物理列定义更新注释。再次启动时注释一致的列不执行 DDL。SQLite 不存储列注释，结构浏览使用实体说明。

`BusinessModules` 自动发现 11 个 `IModuleSeed`，按 `SeedOrder` 再按完整类型名排序。`Bootstrap.InitSeedData` 在主库事务内依次调用 `Apply`。`SeedId.For<T>` 根据稳定业务键生成内置标识。主库保存公共定义，企业仅写增量。目录与参数的缓存以全局和企业修订号区分，提交后才刷新。实体及声明索引已匹配时重复启动零 DDL，无需维护手写升级步骤。详见[表结构与种子顺序](../wiki/foundation/backend-and-data.md)。

OA 业务单号由 `OA-`、上海日期 `yyyyMMdd`、连字符和 12 位独立随机码组成。数据库主键仅用于对象关联。

## 事件与任务运行

在业务库的 `Store.Atomic` 内调用 `IEventPublisher.Publish`。事件与业务数据一起写入，提交后向内存通道或 Redis List 发送事件指针。消费者按对应租户读库，处理成功时在同一事务内删除 `sys_event_outbox` 记录。进程重启或丢失队列信号时，每 30 秒按库补取最多 100 条未完成事件。失败后依次等待 100、200、400 毫秒再试，四次失败后记录错误日志并保留死信。排障时按事件 ID 核对死信与业务状态，避免重复外部副作用。

新事件需实现 `IDomainEvent`，并通过 `EventRegistration` 的 `Subscribe` 注册 `IEventHandler<T>`。事件名称须唯一且版本兼容。处理器访问数据库时使用传入的存储，外部操作应支持幂等重试。测试环境可等待 `EventPump.DrainAsync()` 完成投递。字典与多语言共享修订号，跨节点随提交失效。

手动和自动执行共用任务锁。多节点必须共享 Redis 命名空间，租约有效期为 60 秒，每 20 秒续期一次，续期与释放都会校验持有者。Redis 故障时拒绝执行，单进程内存模式使用进程锁。拥有 `ops.view` 的账号可调用 `GET /api/v1/ops/tasks/{id}/logs` 分页查看执行历史，通过 `traceId` 联查审计。抢锁失败返回 409 并记录 `SKIPPED_LOCKED`。

## 启动配置与覆盖顺序

部署前核对[配置来源、初始化开关与生效条件](配置迁移对照.md)和[发布与恢复步骤](../ops/部署与恢复.md)。

公共 `appsettings.json` 随包交付。下表另列本机三个环境文件提供的覆盖值，均不包含凭据。端口为未显式指定宿主地址时的结果。

| 配置来源 | 主库 | Redis 命名空间 | HTTP 监听 | 常规启动写入 |
| --- | --- | --- | --- | --- |
| 公共配置 | `luxiu` | `luxiu:prod` | `127.0.0.1:9180` | 关闭 |
| 本机 Development | `luxiu_dev` | `luxiu:dev` | `127.0.0.1:5180` | 开启 |
| 本机 Testing | `luxiu_test` | `luxiu:test` | `127.0.0.1:8180` | 开启 |
| 本机 Production | `luxiu` | `luxiu:prod` | `127.0.0.1:9180` | 关闭 |

启动前核实数据库、缓存、数据目录和环境的归属。本机开发和测试配置会在目标库执行结构同步及种子初始化。

配置从低到高按以下顺序覆盖。

1. `appsettings.json`。未指定环境时，ASP.NET Core 默认采用 Production。VS 的启动配置指定 Development。
2. `appsettings.{Environment}.json`。使用完整环境名 Development、Testing 或 Production，注意区分大小写的文件系统。
3. 环境变量使用双下划线，例如 `DataSource__Password`、`Jwt__Secret` 和 `Bootstrap__Password`。
4. 命令行覆盖同名键，例如 `--Server:Port=5181`。VS 启动地址、`ASPNETCORE_URLS`、`--urls` 或宿主 HTTP/HTTPS 端口已指定时，优先使用宿主地址，不再组合 `Server:Address` 和 `Server:Port`。修改 VS 监听地址时同步检查 `Properties/launchSettings.json`。

数组按索引合并。显式空值通常覆盖前一层，`StoragePaths.Root` 对空目录配置查找低优先级的非空值。修改启动配置后重启宿主。

| 配置 | 留空或使用默认值时的行为 |
| --- | --- |
| `Storage:Directory` | 公共默认 `data`，本机三个环境分别指定独立目录。相对路径从程序输出目录解析，与启动时的工作目录无关。自动创建数据目录及 `keys` 密钥环目录，`files` 在首次写入时创建 |
| `DataSource:DbType` | `0` MySQL、`1` SQL Server、`2` SQLite、`3` Oracle、`4` PostgreSQL。更换类型时同步核对目标地址、驱动与库权限 |
| `DataSource:Url` | 填写 .NET 驱动连接参数，省略账号和密码。库名及服务名随环境变化。Oracle 示例中的服务名须与实际服务一致。SQLite 下留空或填 `Data Source=data/main.db` 时跟随数据根目录，其他相对路径从程序输出目录解析 |
| `DataSource:Username` | 公共文件为空，按环境使用独立的连接身份。使用 SQL Server 集成认证时在连接选项中启用，并清空用户名和密码 |
| `DataSource:Password` | 本机联调用受忽略的环境文件，发布时使用环境变量。分号等字符由驱动处理，JSON 中的引号和反斜杠按 JSON 规则转义。SQLite 忽略账号和密码 |
| `Jwt:Secret` | 公共配置留空。生产必须注入至少 32 字符的独立随机密钥。开发和测试若显式留空或长度不足，使用进程级随机密钥，重启后旧登录失效 |
| `Bootstrap:Account` | 系统超级管理员登录名，1 至 64 字符，首位为英文字母或数字，其余可含英文字母、数字、下划线、点和短横线。环境变量为 `Bootstrap__Account` |
| `Bootstrap:RealName` | 姓名，去除首尾空白后 1 至 64 字符。环境变量为 `Bootstrap__RealName` |
| `Bootstrap:Password` | 公共配置留空。首次创建时由本机开发配置或 `Bootstrap__Password` 提供，须符合系统生效的最小密码长度，最长 128 字符 |
| `Bootstrap:Gender` | 首次创建时可选，省略或留空存为 null。显式值为 0 未知、1 男、2 女。其余可选资料为 `NickName`、`Phone`、`Email`、`Avatar`，留空不设，例如可用 `Bootstrap__NickName` 覆盖昵称 |
| `Bootstrap:Title` | 首次创建系统品牌时使用的标题。副标题与水印使用 `Bootstrap:ViceTitle` 和 `Bootstrap:Watermark`，环境变量分别为 `Bootstrap__ViceTitle` 与 `Bootstrap__Watermark` |
| `Web:Origins` | 浏览器来源白名单。发信链接由当前租户参数 `web.public_origin` 单独控制 |

### 生产端口与前端来源

Production 默认监听 `http://127.0.0.1:9180`。公共文件也使用 9180，未指定环境时按 Production 启动。VS 的 Development 配置仍为 5180，Testing 为 8180。变更后核对反向代理上游、健康检查 `/health`、环境变量与服务启动参数。显式指定的监听地址或端口会覆盖默认值。

本机环境文件允许的浏览器来源分别对应 `127.0.0.1` 的 `5173`、`5174` 和 `5175` 端口。同源反代可保持公共 `Web:Origins` 为空。跨域按实际协议、主机与端口填写。代理保留请求 Host、路径和原始查询串，并转发 `/hubs/realtime` 的 WebSocket。参数 `web.public_origin` 独立控制邮件链接。

## 首次启动与结构预检

`Database:Initialization` 下的 `AutoUpgrade=true` 且 `PreviewOnly=false` 才允许常规启动写入。`InitializeTables` 和 `InitializeSeedData` 分别控制结构与种子，`CreateDatabase` 允许创建缺失的 MySQL 主库。公共配置四项全关，本机开发及测试文件四项全开，本机生产文件只开结构与种子，因此普通启动只检查结构。独立库开户使用专门的置备路径。

公共配置中的 `Server:DevelopmentPort` 和 `Server:TestingPort` 仅用于缺少对应环境端口设置时选择监听端口。缺少非生产环境文件时，启动前仍需显式指定隔离的数据库和 Redis 目标，不要沿用生产连接。

首次部署先确认专属空库、隔离 Redis、密钥环和初始密码。预先建库后，可为一次维护进程追加 `--Database:Initialization:AutoUpgrade=true --Database:Initialization:ExitAfterInitialization=true --Database:Initialization:InitializeTables=true --Database:Initialization:InitializeSeedData=true`，成功退出后移除维护参数。`PreviewOnly=true` 优先级最高，只核验现有结构。普通只读启动由 `Database:StartupCheck:CheckTableStructure` 控制结构检查。

本机联调数据根分别为 `E:/LuXiuData/dev`、`E:/LuXiuData/test` 和 `E:/LuXiuData/prod`，运行日志作用域为 `dev-db-v3`、`test-db-v3`、`prod-db-v3`。运行根下维护密钥环、文件、日志暂存与捕获邮件，各路径以本环境生效值为准。

**恢复前先配对密钥环和数据库。** `Storage:Directory` 下的 `keys` 用于保护独立库连接、系统参数密文等数据。恢复文件时还须核实 `Files:Root`，留空才使用数据根下的 `files`。不要把密钥环或生产凭据放入共享构建目录。

### Visual Studio 与本机 MySQL

VS 使用 `Properties/launchSettings.json` 指定的 Development 环境。按 F5 时以 `src/LuXiu.Web.Entry` 为内容根目录，先读取 `appsettings.json`，再读取该目录的 `appsettings.Development.json`。主库连接直接取开发文件的 `DataSource:Url`、`Username`、`Password`。环境变量和命令行仍可覆盖。三份环境文件都含本机连接信息，只保留在工作区。根 Git 忽略规则精确匹配宿主目录内这三个路径，构建、测试与发布均不复制它们，切勿强制加入版本控制。

### 干净检出及正式发布

通用包只带 `appsettings.json`。干净检出无需三份本机环境文件即可构建、发布与执行隔离测试。集成测试宿主使用测试输出目录和临时测试配置。发布到全新空目录，避免旧目录残留的环境文件被宿主读取。

- 在内容根按目标环境提供配置，或显式设置环境变量。测试、开发和生产均使用各自的业务库、缓存命名空间和私有数据路径。
- 实际部署在内容根目录提供部署方自己的对应环境配置，或设置 `DataSource__Url`、`DataSource__Username`、`DataSource__Password`、`Redis__Host`、`Redis__Namespace`、`Jwt__Secret`。Redis 按需提供认证，生产必须使用独立签名密钥。首次空库补种时单独注入 `Bootstrap__Password`。测试签名密钥留空时进程重启后需重新登录。
- 按环境单独设置 `Storage__Directory`、`Files__Root`、`RuntimeLog__SpoolDirectory`、`RuntimeLog__Scope`，确认目录权限。多节点在同一环境内共享密钥环，每个节点使用不同的 `SnowId__WorkerId`。独立部署另核对 `Web__Origins`，再到当前租户参数设置 `web.public_origin` 和 SMTP 发件信息。
- 通用包默认关闭所有初始化授权。首次生产维护需要预先创建专属空库，显式开启自动升级、建表、种子和维护退出开关。已有库普通启动只检查结构，不凭环境名称授权写入。测试库也须预先就绪。

开发和测试启动时，宿主会在建立连接之前检查主库和缓存目标。仅加载公共文件时，开发与测试仍分别回退到 5180 和 8180。缺少相应环境配置时，应显式提供 `DataSource__Url` 与 `Redis__Namespace` 以及环境所需的其余配置，避免继承生产目标。独立 SQLite 或内存缓存模式按各自实际依赖检查。

非空 `ConnectionStrings:Main` 优先于 `DataSource:Url`、`Username`、`Password`。数据库驱动仍由 `DataSource:DbType` 决定。使用分项配置时检查各层是否另有完整连接覆盖。

三份本机环境配置均显式指定 Redis 回环地址。通用包的 Redis 主机留空，必须指定 `Redis__Host` 或完整连接串。Redis 推荐分别设置 `Redis:Host`、`Port`、`Username`、`Password`。默认账号可留空用户名，无认证时密码留空。`Timeout` 对应同步与异步命令，`ConnectTimeout` 对应建连，均默认 `3s`，也可填 `3000ms`。主连接与 SignalR 共享这些选项。非空 `Redis__Connection` 非空时整串优先，忽略上述六项，`Redis__Namespace` 仍独立生效。使用 TLS、多端点等高级选项时可继续使用完整连接串。

### 发号器与节点租约

应用、代码生成模板和 SqlSugar 内部发号共用 Yitter.IdGenerator。公共配置 `SnowId` 定义四项设置，环境变量使用 `SnowId__` 加字段名。

| 字段 | 默认值 | 约束 |
| --- | --- | --- |
| `WorkerId` | 1 | 节点号从 0 到 2 的节点位数次方减 1，默认 0 至 63 |
| `WorkerIdBitLength` | 6 | 节点位数 1 至 15 |
| `SeqBitLength` | 6 | 序列位数 3 至 21，与节点位数之和最多 22 |
| `WorkerPrefix` | snowid | 同一集群固定一致。仅用英文字母、数字、点、短横线或下划线，禁用 dict、lang、permission、session、lock |

每个实例必须使用不同的节点号，并共享 Redis 实例、命名空间、发号前缀及位分配。启动时先抢占 `{Redis.Namespace}:{SnowId.WorkerPrefix}:worker:{WorkerId}`，再执行结构和种子同步。租约有效 60 秒，每 20 秒续期。续期和正常释放均比对完整租约值（随机令牌、机器名、进程号、UTC 启动时间）。续期失败或失去所有权时记录错误并请求停机。内存模式只在同一进程共享发号序列，不能用于多进程协调。

同机异常退出后可立即重启。仅当机器名匹配且确认原进程已退出或进程号已被复用时，Redis 才会原子比对旧值并替换租约。原进程仍在运行、异机、旧格式、无法确认进程状态、租约已易主或 Redis 不可用时，启动仍会被拒绝。异机或旧格式残留需等租约到期。不同主机或独立 PID 命名空间的容器应使用不同机器名，以免误判为同机。

切换节点配置前停止对应实例并确认租约释放。各节点固定使用 `SnowId:WorkerId`，位分配和集群前缀保持一致。不得通过更换前缀绕过租约冲突。

`Files:Root` 可指定私有文件目录。留空使用 `Storage:Directory` 下的 `files`。两个目录的相对路径都从程序输出目录解析。修改根目录前须另行安排已存文件，检查目录归属与读写权限。

SQLite 由 `DataSource:DbType=2` 选择。地址为空时使用数据根下的 `main.db`。切换物理库前核实独立库、密钥环及文件目录的归属。

本机 Redis 监听 `127.0.0.1:6379` 时，用 VS 打开 `LuXiu.sln`，选 `LuXiu.Web.Entry` 为启动项目，按 F5 直接打开 [Swagger UI](http://127.0.0.1:5180/swagger)。首次使用空库时读取开发配置中的初始化密码。首次使用后应及时修改密码。**开发密钥与开发密码切勿用于生产。** 生产部署应选择 Production 环境，通过环境变量注入密钥和首次初始化密码。

单进程开发可用 `Redis__InMemory=true`，重启会丢失会话。需在重启后延续有效会话时，保持 Redis 命名空间、数据库、签名密钥和数据保护密钥环不变。数据根使用构建输出外的持久化绝对路径。

宿主按内容根目录查找配置。开发时直接运行 DLL 应将 `--contentRoot` 指向项目源码目录。生产发布从发布目录加载配置，生产私密值使用环境变量注入。

## 本机启动

从 `server/` 执行下列命令，先确认本机 Development 目标和私有数据目录。示例使用已连接、可写的构建及临时目录，运行配置仍从主工程内容根和环境变量加载。

```powershell
$build = Join-Path 'Z:\Codex\Builds\LuXiu' ("local-" + (Get-Date -Format yyyyMMdd-HHmmss))
$env:TEMP = $env:TMP = $env:TMPDIR = 'Z:\Codex\Temp'
dotnet build .\LuXiu.sln --artifacts-path $build
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$entry = Join-Path $build 'bin\LuXiu.Web.Entry\debug\LuXiu.Web.Entry.dll'
dotnet $entry --contentRoot (Resolve-Path .\src\LuXiu.Web.Entry).Path
```

如果第一次建库在管理员创建前中断，请重新设置 `Bootstrap__Password` 再启动。使用 Ctrl+C 停止宿主。默认地址为 [Swagger UI](http://127.0.0.1:5180/swagger)，[OpenAPI 文档](http://127.0.0.1:5180/swagger/v1/swagger.json) 提供完整契约。使用 `POST /api/v1/auth/login` 提交 `account`、`password`、开启验证码时的 `captchaId` 和 `captchaCode` 及可选 `tenantId`，在 Swagger 的 Authorize 中填入响应的 `data.accessToken`。首次设密使用 `PUT /api/v1/account/password`，切换使用 `POST /api/v1/auth/change-tenant`。切换和改密后使用新令牌。访问令牌有效期为两小时。

## 图形验证码与轮换续期

- 登录前从 `GET /api/v1/auth/tenant-branding?tenantCode=...` 读取 `captchaEnabled`、`captchaMode`、`siteKey` 和 `loginBackground`。`captcha.enabled` 初值为 1，`captcha.mode` 初值为 `ARITHMETIC`（数字计算）。重复初始化保留管理员已选的模式。本地挑战由 `GET /api/v1/auth/captcha?tenantCode=...` 签发，返回模式、`captchaId`、图片 Data URL 和 `expiresIn`。默认有效 120 秒，每个直连来源 IP 默认每 60 秒可签发 60 次，超限返回 429。反向代理下同一出口共享额度。
- `SLIDE` 为可选滑块拼图模式。用 `backgroundWidth/Height` 和 `sliderWidth/Height` 对应原图尺寸，拼块在 `sliderY` 高度水平移动。向 `POST /api/v1/auth/captcha/verify?tenantCode=...` 提交 `{captchaId, tracks:[{x,y,t}]}`。以按下时为原点，记录原图像素整数位移及相对毫秒时间，保留实际纵向移动，10～1200 点，时长至少 300 毫秒。拼图校验机会仅一次。通过后把响应的 `captchaId` 和 `captchaCode` 一起提交登录，凭证最多有效 60 秒且仅可消费一次。
- `ANIMATED` 为四位动态 GIF，答案不区分大小写。`ARITHMETIC` 为动态 GIF 个位数加减算式，填写计算结果（最多两位数）。两者直接提交 `captchaId` 和 `captchaCode` 登录。各步骤应使用相同租户，失败后重新取题。`TURNSTILE` 使用 Cloudflare 组件，将验证结果作为 `challengeResponse` 提交登录。
- `POST /api/v1/site-settings/login-background` 上传公开图片（表单 `file`，PNG/JPEG/WebP，最大 5 MiB）。将返回的 `loginBackground` 随版本和其余品牌字段一起 PUT 到 `/api/v1/site-settings`，传 null 解除关联。登录及切换租户返回的 `user.watermarkConfig`、`GET /api/v1/auth/me` 的 `watermarkConfig` 含 `enabled`、`gapX`、`gapY`、`opacity`（百分比）和 `fontSize`，由当前租户的 `watermark.*` 参数控制。
- 登录、切换租户和改密都返回 `accessToken`、`expiresIn`、`refreshToken`、`refreshExpiresIn`。向 `POST /api/v1/auth/refresh` 提交包含 `refreshToken` 的 JSON 对象即可换取下一对令牌，两个有效期字段均以秒计。每次换发重新计算刷新令牌的七天有效期。
- 客户端同一会话只能同时发起一次续期，并须一起替换两枚令牌。重复使用已轮换的刷新令牌会吊销该会话。登录、切换租户与改密会生成新的会话编号，旧会话的刷新令牌不能影响新会话。登出、停用或到期后须重新登录。
- Redis 模式使用原子命令 `GETDEL` 消费验证码，需 Redis 6.2 或以上版本。Redis 和内存会话只保留当前刷新令牌的摘要。企业表包含可空的 `session_stamp` 列，用于停用和过期后的失效控制。重启后继续使用 Redis 会话需要保留签名密钥和 Data Protection 密钥环。

## 配置与隔离

- 默认主库为 MySQL（`127.0.0.1:3306`），库名见环境表。`Storage__Directory` 用于文件、密钥环和可选的 SQLite 数据库。未指定目录时使用宿主输出目录下的 `data`。SQLite 的独立租户使用 `tenantType=2`、`dbType=2` 和唯一的字母数字、下划线或短横线 `configId`，连接留空即可。文件固定为 `tenant-<configId>.db`。租户创建后不支持在线迁库。
- 外部主库通过 `DataSource__DbType`、`DataSource__Url`、`DataSource__Username` 和 `DataSource__Password` 设置。数据库类型依次为 MySQL 0、SQL Server 1、SQLite 2、Oracle 3、PostgreSQL 4。独立库开户时检测并初始化目标库，缺库时连接账号需具备相应建库权限。外部库提供 `connection` 与可选 `slaveConnections`（由连接字符串组成的 JSON 数组文本）。库连接加密存储，回读为掩码。SQLite 不接从库。请备份和保护数据目录中的 `keys` 密钥环，多节点应共享密钥环。自动化测试支持隔离的 SQLite 与 MySQL 环境。
- 生产环境要求 `Jwt__Secret` 至少 32 字符，并使用真实 Redis 和独立的 `Redis__Namespace`。多节点共享签名密钥、Redis 命名空间及数据库，并分配不同的 `SnowId__WorkerId`（默认 0 至 63）。仅 Development 或 Testing 允许 `Redis__InMemory=true` 单进程模式。Development 使用本机开发专用密钥。
- `branding.allow_tenant_select` 控制未命中域名时是否展示企业下拉，默认开启。命中域名时隐藏下拉并锁定企业。浏览器使用不同主机名时注意跨域白名单和域名匹配规则。
- `GET /api/v1/auth/tenants` 只列真实可选企业。未命中绑定域名且未提供企业时验证宿主超管。`POST /api/v1/auth/login` 的 `data.user` 与 `GET /api/v1/auth/me` 的 `data` 包含 `isSuperAdmin`、`tenantId`、`originTenantId`、`actingTenant` 和 `canSwitchTenant`。超管通过 `POST /api/v1/auth/change-tenant` 传目标企业 ID 切入，传 `"0"` 返回宿主。管理权限保留，`CHANGE_TENANT` 记录原操作者和目标域。
- 租户管理员与员工创建时，若未指定密码，请在响应中一次性保存 `initialPassword` 并首次登录改密。重置密码接口的随机密码字段为 `temporaryPassword`。请勿将密码写入源码或日志。

## 工作台、通知与公告

公告、回执、通知和常用应用由实体扫描随业务表同步。仅在企业截止时间实际改变时更新 `expiry_updated_at`。到期卡片与清单按上海日历日差计算，0 至 7 日和 0 至 30 日包含边界，负值计入已过期。登录有效性按实际截止时刻检查。

公告管理角色需要 `notice.view` 及具体动作权限。指定人员的回执分母按有效人员去重。notice.audience_mode 选择实时归属或受众快照，notice.audience_children 控制是否展开下级部门。动态受众不提供固定分母。工作台直接统计当前可办理的事项，列表只展示前 8 条。打开自动回执公告和主动确认手动回执公告均保留首次时间。通知已读与业务办结独立。

预约服务默认每 1 秒检查已启用且有效的企业，每轮每家最多处理 100 条。到期时重新检查发布人和受众。错过预约超过 5 分钟、发布人失去权限或受众失效时，转为 `RECONFIRM` 等待发布人核对。多实例通过任务锁和公告版本条件更新防止重复发布。发布与撤回事件随公告更新提交，站内通知异步分发或关闭。

## 基础配置与文件

### 租户数据边界

开户创建真实企业及功能授权、根组织、管理员（类型 888）和独立本地存储。文件路径按企业 ID 分隔。独立库连接串用 Data Protection 加密，接口只返回掩码。企业从主库读取全局菜单及配置基线，两种库模式都不复制元数据。

`DictionarySeed` 在主库维护 80 组、309 项内置字典，其中 68 组是只读枚举。可维护字典以类型编码和项值匹配覆盖，企业可新建专属字典类型和项目。`GET /api/v1/dicts/all` 支持重复传 `codes`。返回项带有 `source`、`isOverridden` 和 `canReset`。

管理配置 12 组、OA 19 组和协作、任务、开发与打印 10 组均为双语只读枚举，无默认项。`Dictionaries` 除 Core 外还扫描带 `DictionarySource` 标记的业务程序集。`access_realm` 区分 `SYSTEM` 和 `TENANT`。

验证新增种子时，先从零表主库初始化，再分别开通共享库和独立库企业。核对开户零拷贝、全局修改即时生效、本企业覆盖和恢复默认、其他企业数据隔离，以及重复初始化零写入。

以下路径统一以 `/api/v1` 开头，使用 `POST`，成功后响应壳的 `data` 字段返回表内类型。使用查询结果中的稳定 `id` 或 `code`，按 `canReset` 判断是否可恢复。区划恢复会清除企业自有区划，调用前应确认影响范围。

| 恢复路径 | 所需权限 | 返回类型 | 影响 |
| --- | --- | --- | --- |
| `/dict-items/{id}/reset` | `dict.manage` | `DictItem` | 保留全局项及同组的其他企业专属项 |
| `/parameters/{id}/reset` | `settings.manage` | `Parameter` | 仅允许企业可覆盖参数，联动审批扫描间隔时保留手动设置的任务开关和策略 |
| `/languages/{id}/reset` | `languages.manage` | `Language` | 恢复语种配置，独立于词条草稿 |
| `/languages/{code}/bundle/reset` | `languages.manage` | `LanguageBundle` | 可传查询参数 `key` 和草稿 `version`。省略 `key` 恢复整包，指定键只恢复该键的草稿及发布值 |
| `/regions/reset` | `settings.manage` | `bool` | 清除本企业区划后直接读取全局区划 |
| `/notification-rules/{businessType}/reset` | `settings.manage` | `NotificationRuleView` | 删除企业覆盖并返回最新全局规则，排除宿主回调地址与开关 |
| `/notification-templates/{id}/reset` | `settings.manage` | `NotificationTemplateView` | 按业务、通道和语种恢复目标模板 |
| `/report-datasets/{id}/reset` | `datasets.manage` | `ReportDataset` | 恢复内置数据集并清除本企业对应授权增量 |
| `/open-api/settings/{code}/reset` | `settings.manage` | `EndpointPolicy` | 仅企业域端点可覆盖 |
| `/open-api/defaults/reset` | `settings.manage` | `OpenDefaults` | 恢复开放应用默认策略 |
| `/audit/archive-settings/reset` | `ops.manage` | `LogArchiveSetting` | 同步重置关联归档任务 |
| `/ops/tasks/{id}/reset` | `ops.manage` | `ScheduledTask` | 恢复业务任务配置，同步处理关联归档策略或对应的审批扫描参数 |

业务翻译通过 `DELETE /api/v1/lang-texts/{id}` 删除本企业的覆盖行，随后读取同键全局译文。企业自建的私有记录通过对应业务的删除接口管理。

多节点共享数据保护密钥目录、文件根目录与 Redis 命名空间，不同环境应隔离。缓存修订号为 `rev:global` 和 `rev:tenant:{id}`。

切换企业后客户端重新加载菜单与业务字典，按当前域读取参数、存储配置和审计记录。匿名品牌、验证码和语种请求保持同一目标，未指定企业且未命中绑定域名时使用宿主域。

### 企业策略与本地化

- 系统初始化创建宿主根组织、超管、权限按钮、参数和内置语种。新建企业可直接使用全局基线。
- 简体中文和英文各 3209 键，主库启动按 `InterfaceTexts.json` 同步。企业草稿和发布包分别只存 `{changed,removed}`。`LanguageBundle.overriddenKeys` 返回两个版本中修改和删除的全部键，按 `StringComparer.Ordinal` 去重、排序。宿主和未覆盖的企业返回 `[]`。单词条恢复按钮按该数组判断，整包恢复使用 `canReset`。`POST /api/v1/languages/{code}/bundle/reset` 传 `key` 同时恢复草稿和已发布版本的该键，省略 `key` 恢复整包，可传 `version` 校验并发。
- 全局菜单包含 10 个分组、40 个内置路由和 43 个按钮，使用稳定 ID 与语义图标。维护菜单只允许超管，企业授权变化在下次请求生效。
- 员工角色分配、重置密码、解锁分别支持 `user.assign`、`user.reset_password`、`user.unlock`，保留 `user.manage`。单独授权按钮可显示员工入口并在数据范围内读列表和选项，不授予员工创建或导出。账号会话入口须具备 `user.sessions`。具备该权限者可以读取本人会话并以 `isCurrent` 识别当前连接，不能通过该入口下线本人。查询其他账号仍需符合数据范围和 `sessionAdmin` 策略，不能读取其他系统超管的会话。主动退出操作检查 `logoutMode`（CURRENT、ALL、BOTH）。
- 界面词条在 `/api/v1/languages/{code}/draft` 增量维护，通过 `/publish` 发布，客户端按 `/bundle` 获取已发布版本。企业可选语种在 `/api/v1/languages/tenant` 维护，空集合使用本租户启用语种。个人通过 `/api/v1/account/language` 保存偏好，登录后变更语言仍通过退出重登生效。
- 可覆盖的参数通过 `POST /api/v1/parameters/{id}/reset` 恢复。到期提醒的企业接收渠道为 `channel`，系统管理员接收渠道为 `systemChannel`。
- `GET /api/v1/expiry-reminders/deliveries` 按当前接收域过滤，`GET /api/v1/tenants/{id}/expiry-deliveries` 按到期企业过滤。`ExpiryDelivery.tenantName` 是到期企业的当前名称。`ExpiryReminders.Deliveries` 先过滤分页，再按当页 `tenantId` 批量查名。该字段只读、不入库，企业已删除时可为空。
- 系统邮件和验证码时限读取当前租户参数，锁定提醒使用通知规则，发布方式、正文格式、回执方式由企业配置新建初值，单条公告仍可指定。报表执行预算和打印布局安全边界沿用现行实现。

### 公告与文件生命周期

- 主库和独立库的公告、阅读、附件和文件实体由 `InitTable` 自动发现。
- `GET /api/v1/notices/draft-defaults` 返回生效策略，配置来源为 notice.publish_mode、notice.content_format、notice.receipt_mode。正文格式参数、草稿配置与公告记录统一使用 `PLAIN`（纯文本）或 `HTML`（富文本）。正文和译文支持最多 100 万个 Unicode 码点，HTML 清洗后也受此限制。附件按 attachmentFileIds 顺序显示，调整顺序需要重新审批。
- 个人公告统一从站内消息进入。回执待办分组指向 /messages?category=NOTICE，单条回执打开收件人详情。用户可标记已读，不能删除站内消息。
- 公告受众可使用 `/notices/mine/{id}`，管理详情使用 `/notices/{id}/manage`。管理访问不记录本人已读。业务回执和实际阅读分别统计。草稿预览不写入草稿和回执，发布预演按当前有效受众计算，发布时重新计算。
- `GET /api/v1/files/limits` 提供单文件限制。file.blocked_extensions 优先于 file.allowed_extensions。Files:PreviewMediaTypes 控制可用格式，空串禁用。预览使用实际内容类型、禁嗅探和沙箱响应，文本只按 UTF-8 纯文本处理。
- 文件默认 SCOPE，可设为 ORG 或 PRIVATE，均在原权限范围内收窄。转交校验来源及目标，保留创建者。普通删除保留原对象和归属，保留期由删除时的 file.recycle_days 决定。回收站过期后禁止恢复。独立任务 file_purge 按 Files:CleanupIntervalMs 轮询并清除到期对象，与日志归档开关分离。批量操作一次最多 100 项。头像仍使用个人资料的独立对象清理逻辑。
- 文件页可分别授权 `file.upload`、`file.download`、`file.delete`、`file.restore`、`file.purge`、`file.transfer`。这些细粒度权限隐含 `file.view`。具体动作的授权和数据范围见[文件与存储](../wiki/modules/file-and-storage.md)。个人可按公告权限访问已授权附件。

### 高德行政区划同步

系统没有区划种子。企业尚无区划记录时查询全局区划，企业自行同步后只使用本企业的数据。两处均为空时返回空列表。`POST /api/v1/regions/reset` 清除本企业的覆盖并恢复全局查询。

在系统参数的 `region` 分组维护 `region.amap_key`（高德地图 Web 服务 Key）。宿主可配置全局密钥，企业可单独设置密钥覆盖全局值。密钥加密保存，接口只返回掩码。空库不预置区划，企业没有自有区划数据时读取全局区划。一旦本企业完成同步，列表与详情均只读取本企业数据。恢复默认后继续读取全局区划。多实例需共享 Redis 与数据保护密钥环。

- 宿主与企业均需 `settings.manage`。向 `POST /api/v1/regions/sync-amap` 发送 `{}` 默认同步全国至乡镇街道，发送 `{"maxLevel":3,"provinceCodes":["330000"]}` 仅同步浙江至区县。省码允许两位或六位，省略或空数组表示全国。
- HTTP 200 返回任务快照。轮询 `GET /api/v1/regions/sync-amap/status`，以 `SUCCEEDED` 或 `FAILED` 判断结果。同一租户重复发起返回 409。批次为一次全国请求及四级模式下所选各二级节点的请求，重试不重复计数。
- 层级按高德返回的 `level` 映射，`province` 为 1、`city` 为 2、`district` 为 3、`street` 为 4。父子关系允许跳级，例如东莞市下的万江街道为四级，父节点仍是东莞市。省直辖县若返回 `district` 则为三级。
- 拉取完成后按当前租户和编码批量写入，保留 ID、启停状态、备注和源中未返回的记录。街道按父编码与规范化名称生成稳定编码，若名称改变会产生新编码。已同步的错误层级随下次同步相应省份时更新，纠正街道需选择四级。区划仅提供查询与高德同步，不提供手工新增、编辑或删除。
- `Amap:BaseUrl` 默认指向高德 HTTPS 服务，HTTP 仅供本机回环模拟。每个任务的默认请求间隔为 250 毫秒（`Amap:IntervalMs`），单次超时 20 秒（`Amap:TimeoutSeconds`）。高德限流及瞬时网络异常最多退避重试三次。共用全局密钥的企业共享上游配额。

### 当前租户参数热更新

通过参数配置页面或 PUT /api/v1/parameters/{id} 修改本租户参数。缓存按租户和参数修订号区分。已发出的验证码和邮件链接保留原有效期。

| 业务 | 当前租户参数与生效时机 |
| --- | --- |
| 登录页 | `branding.allow_tenant_select` 未命中域名时控制租户选择。验证码开关和模式由品牌接口下发，切到 TURNSTILE 前先保存 `captcha.site_key`、`captcha.secret` 并核对 `captcha.verify_url`。窗口和频率用 `captcha.issue_window_seconds`、`captcha.issue_limit` |
| 文件和导入 | `file.preview_media_types` 为受支持类型的逗号列表，空值关闭预览。`file.probe_timeout_ms` 控制探活。`excel.import.max_upload_bytes`、`excel.import.max_rows` 同时用于限额展示和预检，HTTP 接收仍受 Multipart 限制 |
| 业务上限 | `pagination.max_size` 控制普通列表，`localization.max_interface_text_length` 限制译文编辑。报表和打印读取当前域生效参数，报表按来源行数、导出行数、分页上限逐级限幅 |
| 后台任务 | `notice.batch_size` 控制预约公告批次。`log_archive.batch_size`、`log_archive.max_run_seconds` 控制归档执行。保存 `log_archive.zone` 会重新计算 Cron 任务的触发时间。通过 `PUT /api/v1/audit/archive-settings` 提交新的 `runAt`（`HH:mm`）会切换为每日调度。省略、传 `null` 或空白字符串均保留现行时刻和调度表达式 |

`captcha.secret` 与 `mail.password` 用数据保护密钥环按用途加密，编辑留空或传掩码保留原密文。列表、详情和导出均不提供明文。修改参数需要 `settings.manage`。

### 参数的初值与运行值

`ParameterSeed` 在主库定义 102 项参数。租户仅可覆盖 `isTenantOverridable=true` 的定义，按 `code` 读取本域覆盖或全局值。后台自定义参数只有在有调用方读取时才影响业务。

下表列出六个常用参数与对应的 ParameterSeed 初值配置键。

| 参数 | 可选覆盖键 | 谁可调整 | 实际用途 |
| --- | --- | --- | --- |
| `site.title` | `SiteTitle` | 全局、租户 | 登录页和工作区在无品牌标题时使用 |
| `pagination.defaultSize` | `DefaultPageSize` | 全局、租户 | 普通列表未传条数时使用，参数范围 1 至 100，生效值不超过 `pagination.max_size` |
| `file.maxUploadMB` | `MaxUploadMB` | 全局、租户 | 单文件上限 1 至 100 MiB，另受宿主上传限制，导入另有 `excel.import.*` 限制 |
| `login.maxAttempts` | `LoginMaxAttempts` | 全局、租户 | 登录失败锁定阈值，1 至 100 次 |
| `login.lockMinutes` | `LoginLockMinutes` | 全局、租户 | 触发锁定时采用的时长，1 至 1440 分钟 |
| `password.minLength` | `PasswordMinLength` | 全局、租户 | 初始、创建、导入、重置和修改密码时校验，范围 8 至 128，不重新验证存量密码长度 |

登录和切换租户返回的 `data.user`、`GET /api/v1/auth/me` 的 `data` 都提供 `siteTitle`、`defaultPageSize`、`maxPageSize`，无需参数管理权限。界面优先用非空的 `tenant.title`，其次用 `siteTitle`。匿名品牌接口优先匹配企业绑定域名，未匹配且未指定企业时使用宿主品牌。租户详情仍返回原值。普通列表显式条数超限会报错，报表查询、导出使用独立的 `report.*` 限制。

`ScheduledTaskSeed` 初始化归档策略与任务。`tenant_expiry`、`log_replay`、`notice_presence`、`mail_delivery`、`api_key_revocation` 仅在宿主域调度。`oa_sla`、`notice_publish`、`file_purge` 和 `log_archive` 随每轮调度遍历启用企业，使用全局配置或本企业覆盖。`NotificationSeed` 与 `NotificationTemplateSeed` 分别在主库补齐 5 条全局通知规则和 20 份双语模板。`Notifications:InitialRule` 只在创建缺失规则时生效，后续启动保留管理员修改。新企业直接继承生效规则和模板，首次修改才写入本企业覆盖。

- 本地对象按 `{tenantId}/{相对目录}/{GUID}` 写入 `Files:Root`，文件根留空时使用数据根下的 `files`。配置中的 `basePath` 只接受安全相对目录。文件保留上传时的存储键，更换默认配置后仍按原键读取。LOCAL 探活在配置目录创建并自动删除探测文件。OSS、MINIO、S3 仅检查端点格式与 TCP 连通性，不验证云端鉴权，也不向远端传输文件。

## 管理端与签名接口写入

- 组织必须提交 `parentId`（根组织传 0）、`orgType`、`sortNo` 和 `status`。岗位填写排序与状态，角色另填 `dataScope`。账号需提交 `employeeStatus`、`employmentType` 和 `status`。性别可空，清空主岗后兼岗不会升为主岗。
- 开户必须提交 `tenantType`、`status`、`adminAccount`、`adminRealName` 以及有效套餐或非空 `grantedMenuIds`。独立库另填 `dbType`。根组织的类型与排序从全局参数 `org.root_type`、`org.root_sort_no` 取得。
- 公告明确提交 `noticeType`、`priority`、`audienceType`。正文格式、发布方式与回执方式由当前租户的 `notice.content_format`、`notice.publish_mode`、`notice.receipt_mode` 决定。编辑通知规则时显式提交各开关、时间窗、时区和催办限制。
- 生成器物理表导入填写 `moduleName`、`templateCategory`（初次导入为 `CRUD`）。新列控件和查询方式取启用字典 `codegen_control_type`、`codegen_query_type` 的默认项，列表和表单开关取 `codegen.in_list`、`codegen.in_form`。主键及保留列不可编辑。
- 开放应用须明确提交状态、每分钟请求上限和授权范围。更新端点策略须提交 `rateLimitPerMin`，显式 null 取消单端点上限。轮换凭据须传 `graceMinutes`，0 表示立即撤销旧密钥。
- 其余写入字段请按 Swagger 中的必填清单提交。必填的布尔值和排序允许显式 false 和 0，缺失会返回 HTTP 400。

## 组织导入

从 `GET /api/v1/org-imports/template?kind=orgs` 或 `kind=users` 下载 UTF-8 BOM CSV，追加 `&format=xlsx` 获取 MiniExcel 工作簿。两种格式都走预检和一次性提交，工作簿中禁止公式。请保留模板列顺序。

组织列为 `code,name,parentCode,orgType,sortNo,remark,status`。新增和更新均须填写组织类型 `orgType`、排序 `sortNo` 与启停状态 `status`。请使用启用的组织类型编码，排序允许显式填写 `0`。任一项留空时，预检按行报错，提交时须先修正后重新预检，或明确选择跳过错误行。支持在同一文件中创建父子节点。

账号列为 `account,realName,orgCode,posCode,phone,email,employeeStatus,employmentType,status`。新增和更新都要填写有效的在职状态、用工性质、启停状态。账号引用组织或岗位前需先建好对应记录。导入仅更新模板对应的字段，保留原角色和口令。

以 multipart 的 `kind`、`file` 和 `mode` 提交到 `/org-imports/preview`，文件默认最大 5 MiB，最多 500 行数据。预检令牌绑定租户与操作人，15 分钟有效。预检须显式选择 `CREATE_ONLY` 或 `UPSERT`。提交 `/org-imports/commit` 时必须携带相同的 `mode`、`importToken` 和布尔值 `skipErrors`。如存在异常行，需明确传 `skipErrors=true`，否则保留令牌等待确认。开始执行时原子消费令牌，事务失败后重新预检。仅成功创建账号时返回一次性初始密码，首次登录要求修改。

## 报表、打印与运维

数据集目录读取全局内置数据集和本企业增量。授权名单、报表定义和打印快照按当前域隔离。`Reports.Main` 指向 `db.Context`，共享库按租户过滤，独立库使用本企业库。`Reports.Available` 要求启用数据集，且内置按编码、自定义按来源类型核验来源权限。`organization` 与 `org_staff_summary` 需 `user.view`，`notices` 需 `notice.view`，`files` 需 `file.view`。`GET /api/v1/report-datasets/tenant-options` 在企业域只列出当前企业，宿主域返回空列表。未配置名单时仅跳过名单检查，显式保存时只接受当前租户标识或空名单。清空名单后数据集不可用。报表执行取 `report.view` 与来源权限的数据范围交集。

[ReportDatasetSeed](src/LuXiu.Application/Modules/Reporting/Services/ReportDatasetSeed.cs) 在主库按编码补齐 4 个内置数据集。预选列排除原始主键 `id`，保留可映射到名称的 `orgId`。`POST /api/v1/report-datasets/{id}/reset` 在一个事务内移除企业覆盖及本企业授权名单，再读取全局定义。

`GET /api/v1/report-datasets/source-options` 仅需 `datasets.manage`，返回 `ReportSourceOption[]`，每项含 `value`、`label`、`fields`。`fields` 按定义顺序返回 `{key,label,numeric}`，不暴露租户数据集和组织。`GET /api/v1/reports/options` 需 `report.view` 或 `report.manage`，`data.sources` 复用相同来源与字段，`data.orgs` 和 `data.datasets` 按权限过滤。内置组织人员汇总按实际来源返回 `sourceType=org_staff_summary`。来源字段、数据集字段和 `datasets[].filters[]` 由 `ReportFields.Describe` 统一命名，`orgId` 为「所属组织 / Organization」，`department` 为「组织名称（文本）/ Organization name (text)」。每个筛选项含 `key`、`label` 及可选的 `options`（`value`、`label`）。公告状态与文件状态分别来自只读字典 `notice_status`、`file_state`。`configJson` 支持 `groupBy`、`columns`、`filters`、`aggregates`、`metrics`、`sort`。请求和保存定义的分组字段只使用 `groupBy`，不读取旧字段 `dimensions`。查询与导出共享字段白名单，分页前统计汇总，超出源行数拒绝整次查询。`GET /api/v1/reports/limits` 与 `GET /api/v1/print-templates/limits` 返回当前生效的预算。企业可调低限制，全局系统参数决定资源上限。

`GET /api/v1/print-templates/bindings` 列出业务和报表字段。模板的 `binding.type` 取 `user`、`org`、`notice`、`file`、`report` 或 `oa`。报表须提供 `binding.reportId`，审批可指定 `definitionId`。样例预览沿用 `/preview`。发布后 `POST /api/v1/print-templates/{id}/render` 按 `recordId` 或报表 `query` 读取授权数据。`versionId` 可选，须属于当前模板。草稿不会改变已发布快照。`/retire` 退役后仅保留查看和样例预览，历史版本也不能发起真实打印。

`GET /api/v1/print-templates/{id}/record-options` 要求 `print.view` 和来源读取权限，按 `keyword` 分页搜索，返回 `Page<PrintRecordOption>`。`value` 是字符串主键，`label` 是可读名称。省略 `versionId` 时取草稿绑定，传入时使用本模板的发布快照。无绑定或报表绑定返回空页。 用户、组织、公告和文件依次要求 `user.view`、`dept.view`、`notice.view`、`file.view` 并执行各自的数据范围过滤。审批要求 `oa.instance.print` 和本人发起、任务或抄送的可读范围。详见[打印选择器与权限](../wiki/modules/reporting-and-datasets.md)。

系统在线用户列表按访问令牌有效期展示。Redis 模式在当前命名空间维护有序集合，刷新续期、切换租户与登出同步更新。手动结束会话同时吊销刷新资格。超管可启停公告预约扫描和到期统计，暂停时仍允许手动执行。审计支持按 `traceId` 联查，日志按域与类别筛选，原始耗时未知时保留空值。

代码生成器受 `Codegen__Enabled` 控制。公共默认关闭，本机 Development 和 Testing 显式开启，生产即使覆盖为 true 也拒绝读取元数据和预览。使用当前工作域的库元数据校验表与列。`POST /api/v1/devtools/codegen/preview` 提供即时预览，导入配置后可按版本保存、同步物理列、预览与下载。配置保存在当前域的 `sys_gen_table`，删除配置不改物理表。CRUD、TREE、SUB 均从同一套预览文件写入 ZIP，生成器不向工作区写文件。树表与主子表写入模板采用长整型 id，按租户隔离列和软删除列生成过滤。接入项目时核对主键、控件、权限、路由、业务校验和外键类型，按需接线菜单及模块注册，避免将系统内置表直接作为通用写接口。

即时预览与已保存模板共用 `GeneratorPage.cs` 的 `VuePage`。页面采用 TDesign Vue Next、`tdesign-icons-vue-next` 离线图标和 Tailwind CSS v4 工具类。`CRUD` 使用 `t-table`，`TREE` 使用 `t-enhanced-table` 和 `t-tree-select`，`SUB` 追加可编辑明细表。提供分页参数时使用 `ListPagination`。

## 开放网关、实时通道与通知规则

`GET /api/v1/open-api/apps/{id}/keys` 返回 `keyLabel`。`GET /api/v1/open-api/calls/{id}/items` 返回 `resourceType` 与可空 `resourceName`。批次用户名称只在具备 `user.view` 且用户位于可见组织范围内时返回。

创建和轮换密钥时仅一次返回明文。生产部署须持久化并跨节点共享 Data Protection 密钥环。

`OpenCatalog` 包含 72 个签名端点和对应全局策略。`GET /api/v1/open-api/endpoints` 按应用域分别提供 11 个系统域、61 个企业域端点。系统域的概览、企业管理及日志路径为 `/api/v1/open/overview`、`/api/v1/open/tenants` 及其子路径、`/api/v1/open/system/logs/login` 与 `/api/v1/open/system/logs/operations`。`system.tenant.*`、`system.log.*` 是签名范围码，关联权限见[签名目录](../wiki/modules/open-api-gateway.md)。企业可覆盖本域端点策略与默认额度。

业务入口统一位于 `/api/v1/open/`。普通请求体最大 1 MiB，上传按 Multipart 和文件服务限制校验，代理需保留原始路径、查询串顺序和编码。使用 `X-App-Key`、`X-Timestamp`（Unix 秒，允许相差 300 秒）、`X-Nonce`（10 分钟内不可复用）和 `X-Signature`。签名原文由 HTTP 方法、带查询串的原始路径、时间戳、随机串和原始正文 SHA-256 小写十六进制摘要按顺序以 LF 连接，末尾无换行。签名值为 HMAC-SHA256 小写十六进制。按应用滚动统计最近 60 秒请求，调用记录支持按 `traceId` 联查。

密钥管理使用 `/api/v1/open-api/apps/{id}/keys`，可并行签发和独立吊销。未传 `X-Key-Id` 时使用当前主密钥。轮换可用 `graceMinutes` 保留旧密钥过渡期，期间需指定旧编号。写入、签发与上传须传 `Idempotency-Key`（8–128 位字母数字或 `._:-`），`notices.write` 省略时由网关对本次随机串求摘要作为请求键。重试时保持请求路径、请求体及业务键不变，重新生成随机串和签名。成功复用返回 `Idempotency-Replayed: true`，一次性口令不重发。调用详情与尝试记录分别见 `/api/v1/open-api/calls/{id}` 和其下的 `attempts`，批次项见 `items`。日志不记录原始正文，主密钥和幂等结果使用 Data Protection 加密。

SignalR 地址为 `/hubs/realtime`。生产环境使用 HTTPS 和 WSS，网关日志需关闭查询串记录。连接时核对 JWT 和有效会话，按主体、会话和租户分组。客户端处理 `forceLogout`、`notificationChanged`、`pendingChanged`，重连时重新拉取未读数及待办。多节点使用同一 Redis 命名空间转发事件。

`GET /api/v1/notification-rules` 按业务类型返回生效的 `NotificationRuleView[]`。公告审批、发布、回执、租户到期和系统提醒均在全局种子中启用站内通知，仅租户到期同时启用邮件。企业继承时不会获得宿主的 Webhook 地址或开关，试投递和后台投递遵守同一限制。

`PUT /api/v1/notification-rules/{businessType}` 提交列表中的 `version` 和五个开关、起止小时、时区、催办间隔、每日上限，版本冲突返回 409。`webhookUrl` 省略或提交掩码只保留本域已配置的地址，显式 null 或空白清除并须关闭回调。保存和恢复均返回 `NotificationRuleView`，只有企业存在覆盖时 `isOverridden` 和 `canReset` 才为 true。宿主或未覆盖企业调用恢复接口返回 403。

到期提醒仅实际入队后标记。静默时段暂缓，业务办结时关闭各渠道记录。默认每 2 秒按租户抢锁检查到期投递，每租户每批最多 20 条。未配置的外部渠道投递会返回 `ATTENTION`，不会回显底层异常。外部接收方应允许重复投递，外部发送和本地状态保存无法跨系统原子提交。

- `mail.mode` 默认 CAPTURE，只将 eml 保存到 `mail.capture_folder`，留空使用当前 `Storage:Directory` 下的 `mail` 子目录。生产发信前设置 `mail.host`、`mail.from`、`mail.port`、`mail.transport` 和按需提供的 `mail.username`、`mail.password`，再切换模式为 SMTP。默认 587、STARTTLS，支持 SMTPS。连接、读取、写入分别限时 5000 毫秒。每次发信重新核对配置。修改 `mail.delivery_interval_ms` 将同时更新投递任务的间隔及下一次执行时间，保留启停状态。之后若在调度页改用自定义 Cron，则以任务表为准。每轮读取 `mail.delivery_batch_size`。
- Webhook 地址按租户与业务类型加密。当前租户参数 `notification.allowed_webhook_origins` 用英文逗号分隔精确来源（含协议及非默认端口），留空禁止外发，不跟随重定向。生产环境仅配置受信任的 HTTPS 来源。

## 功能授权与运行维护

- 套餐保存授权菜单集合，修改套餐后显式同步至关联企业。收回企业授权后，原角色关联不再产生访问权限。套餐无人数限制或存储容量配额。
- 默认存储按租户独立维护，远端配置仅保存、加密和探活，实际文件仍保存在本地。公告附件由文件管理权限上传，已有文件按查看权限选择。受众经公告专属地址下载，不需要文件中心查看权限。
- `login.maxAttempts` 和 `login.lockMinutes` 默认 5 次、15 分钟。锁定时按已配置且启用的规则通知管理员。本人资料显示真实手机号，列表及登录信息使用掩码。本人头像限 PNG、JPEG、WebP，最大 2 MiB。
- `POST /api/v1/exports/{resource}` 支持 `users`、`roles`、`orgs`、`positions`、`tenants`、`tenant-packages`、`dict-items`、`parameters`、`audit-logs`。表头按请求语言显示，业务状态与枚举复用报表和打印的租户字典译文。字典存储值、技术编码、HTTP 响应码与链路 ID 保持原值。请求体使用列表筛选字段，导出忽略分页并限制 10000 行。报表、审计与管理导出默认 xlsx，可传 `format=csv`。文本单元格防止电子表格公式执行。
- 审计列表和详情默认遮蔽 IP。使用 audit.view 查询当前租户，单次查看来源地址和明文导出另需 audit.ip，操作本身留痕。
- `log_archive` 初始每日上海时间 00:00 执行。`ScheduledTaskSeed` 初始化审计、运行、开放调用、任务四类保留天数与开关。`runAt` 留空保留当前调度。按工作域归档，独立企业的归档数据随本企业库备份。查询可选 `source=LIVE`、`ARCHIVE` 或 `ALL`。
- 9 个内置任务中，`log_replay` 和 `notice_presence` 分实例领取，其他任务按工作域与任务编码互斥。状态 1 自动运行，2 暂停但允许手动运行，3 禁用。仅日志补写允许原节点失败记录单次重试。任务支持六段数字 Cron 或 1000 至 86400000 毫秒间隔，按 `log_archive.zone` 计算。错过时 `IGNORE` 或 `SKIP` 跳过，`DEFAULT` 或 `FIRE_ONCE` 最多补执行一次。开放应用采用 HMAC，`api_key_revocation` 负责停用已过期的应用。
- `GET /health/live` 用于存活探测，`GET /health/ready` 检查主库和缓存，依赖不可用时返回 503，沿用健康结果缓存窗口。`GET /health` 保持原响应。系统运维可查在线接口说明及缓存组，按白名单组清理。缓存数包含当前节点的业务条目及命名空间内的 Redis 条目，字典和译文通过共享代次失效。会话组只读。

## 验收

默认只验收改动涉及的模块与关联链路。先跑完对应的前后端测试模块，再启动或复用真实前后端服务，在 Chrome 可见临时标签页联调主流程、次级弹窗与表格，核对选项的网络请求来源、桌面和 390×844 手机视口。范围内全部红线必查。仅负责人明确要求“全量”时才执行全量测试或全量实机联调。结束或中止时关闭并复核临时页，停止额外启动的临时服务并确认端口释放。

真实业务库中的联调记录默认保留，用拟真名称和正常编码，禁用“测试”“临时”“test”“qa”“demo”等标记。隔离自动化数据库和额外服务按验收流程清理。

默认不操作桌面鼠标、键盘或抢占焦点，不动用户原有浏览器标签页。本机 Visual Studio 已打开且后端代码改动需要重启运行中的后端（如 `5180`）时，已获授权直接通过该窗口重启后端调试会话，随后立即释放窗口控制并清理辅助进程。

[EmptyDatabaseBootstrapTests.cs](tests/LuXiu.Tests/EmptyDatabaseBootstrapTests.cs) 从零表主库验证空库启动、两类企业零拷贝开户和二次启动零写入。[EntitySchemaTests.cs](tests/LuXiu.Tests/EntitySchemaTests.cs) 实测缺列、缺索引、类型与可空约束变动、预检阻断和额外物理列保留。[GlobalBaselineTests.cs](tests/LuXiu.Tests/GlobalBaselineTests.cs) 覆盖配置恢复、双层缓存和企业任务调度。

本地真实集成验收设置 `LUXIU_TEST_MYSQL=1`、`LUXIU_TEST_MYSQL_USER`、`LUXIU_TEST_MYSQL_PASSWORD`、`LUXIU_TEST_REDIS_PORT=6379`，从环境提供仅供测试使用的数据库账号。测试会在回环 `LUXIU_TEST_MYSQL_PORT`（默认 3306）新建随机 `luxiu_test_<32位随机GUID>` 主库及独立租户库，并使用 `luxiu:isolated:<随机GUID>` 命名空间。启动前校验实际目标，自动化集成测试不会使用固定的 `luxiu_test`。常规业务用例显式关闭验证码，登录专项单独验证环境默认值和开关行为。正常结束时仅清理本轮创建的库和命名空间。SignalR 用两个应用宿主验证跨节点转发，外部邮件和回调使用可控适配器。

后端 `server/tests` 有 61 个 C# 文件、327 处测试声明（242 个 `Fact`、85 个 `Theory`）。默认按方法名筛选。设置 `LUXIU_OPENAPI_OUTPUT` 为已有目录下的 JSON 文件完整路径，再运行 `LoginLogoutAndOpenApi` 导出契约。`NotificationRulesProtectSecretsAndGovernActualDelivery` 仅在同时配置 MySQL、真实 Redis 与输出路径时写入共享库及独立库的环境证据。

## API 错误与语言

请求可设置 `Accept-Language`。服务端按权重从启用语种中匹配，优先完整语种代码，其次同一主语言。无匹配时优先选择 `zh-CN`，中文未启用时选择第一个启用语种。响应通过 `Content-Language` 标识语言。

菜单和字典运行态按 `SysMenu/title`、`SysDictType/name`、`SysDictData/label` 查询译文，详情保留原始值。不同租户的同名词条独立保存。译文按请求批量获取，节点本地缓存以共享版本号失效。批量写入空白译文会移除对应翻译。

`GET /api/v1/lang-texts/error-options` 需 `languages.manage`。`LanguageTextsController.ErrorOptions` 将 `ErrorCatalog.All` 的 242 项按错误码（`StringComparer.Ordinal`）排序，返回 `TranslationErrorOption[]`，`value` 为错误码，`label` 为请求语言对应的英文或中文内置提示。

`GET /api/v1/lang-texts/menu-options` 只需 `languages.manage`。响应 `data` 为按排序号和标识排列的扁平数组，每个节点含字符串 `id`、`parentId` 和当前请求语言的 `title`，以及整数 `sortNo`。根节点的 `parentId` 为 `"0"`。宿主超管能翻译全部菜单，企业域（包括超管代管时）只允许已获企业授权、启用且不专属超管的节点。停用父节点会同时排除下级。

`GET /api/v1/lang-texts` 和 `GET /api/v1/lang-texts/{id}` 按同一菜单范围过滤译文。`targetLabel` 是请求语言下的菜单标题、字典类型名称、字典项标签或内置错误提示模板，无法解析的目标返回 `null`。译文原文和目标语种仍分别读取 `content`、`langCode`。

`GET /api/v1/oa/definitions/dictionary-options` 需 `oa.definition.manage`。`OaDefinitions.DictionaryOptions` 仅列当前租户启用的字典类型，按 `orderNo`、`code` 排序并翻译名称。返回 `OaDictionaryOption[]`，`value` 为类型编码，`label` 为本地化名称。该接口供流程设计器选择字典，不要求额外的字典管理权限。

客户端按稳定的 `code` 分支，显示 `message`，使用 `traceId` 联查。模板参数放在 `details` 中，例如 `FIELD_TOO_LONG` 携带 `field` 和 `max`。模型校验的 `MODEL_VALIDATION_FAILED` 携带 `details.fields` 字段名数组，租户到期错误携带字符串 `details.tenantId`。不回传绑定器原始消息或用户提交的值。

新增错误时在 Core 下的 `ErrorCodes.cs` 和 `ErrorCatalog.cs` 登记常量、HTTP 状态和两种语言的同名占位符，通过 `Fault` 传递公开参数。Web 层通过 DI 解析 `IErrorMessageLocalizer`，优先使用 `SysErrorCode`、实体 ID `0` 和对应大写错误码的译文，查无记录或服务不可用时回退内置双语目录。运行测试前将 `LUXIU_ERROR_CATALOG_OUTPUT` 指向已有目录下的文件，可导出以 `error.<CODE>` 为键的 JSON 目录供前端同步。

### 认证集成与本人绑定

在系统配置的「认证集成」维护本租户登录方式。宿主与企业查看均需 `settings.view` 或 `settings.manage`，写入及探活需要 `settings.manage`。创建返回 201，编辑在请求体传 `version`，删除在查询串传 `version`。有关联身份时先解绑，再删除或更换身份源。密钥单独通过 `secret` 写入，读取只得到掩码，更新传空值或 `******` 保留原密钥。更改密钥接收端需要重新提交密钥。

`configJson` 是 JSON 对象序列化后的字符串，禁止写入密钥。LDAP 配置 `host/port/useSsl/baseDn/bindDn/userFilter/accountAttr/nameAttr/emailAttr`。部署方通过 `Authentication__AllowedLdapServers` 明确允许的目录地址，格式如 `directory.example.org:636`，多个地址用英文逗号分隔，未指定时拒绝连接。使用 LDAPS 或 StartTLS，主机需信任目录证书。搜索过滤器如 `(uid={account})`，AD 可用 `(sAMAccountName={account})` 并对应设置账号属性。需能读取稳定的 entryUUID 或 objectGUID。留空 bindDn 表示匿名搜索。

OAuth 配置 `authorizeUrl/tokenUrl/userInfoUrl/redirectUri`，均使用不带查询串或片段的 HTTPS 域名地址。授权范围用 `scope`，企业微信提供 `corpId/agentId`，其他类型提供 `clientId`。通用 OIDC 使用授权码、PKCE S256 与 UserInfo 获取身份，未使用 ID Token 作为登录凭证。企业微信使用企业应用扫码登录、gettoken 和获取访问用户身份接口，钉钉使用个人用户令牌和本人通讯录接口，飞书使用 v2 令牌和用户信息接口。第三方探活只做参数及密钥完整性检查。

登录页调用 `GET /api/v1/auth/providers?tenantCode=...`。前端在发起授权的浏览器会话中暂存 state 与 providerId，回调先核对 state 再向后端提交 code 和 state。state 有效期 5 分钟，单次使用。绑定时 authorize 传 `bind=true`，发起和回调均携带原会话 Bearer，返回 `bound=true` 时保留当前会话。登录回调返回 `bound=false` 时使用新令牌。账号由管理员预先创建，只有已绑定身份才能通过外部认证登录。未绑定时返回 HTTP 403 和 `EXTERNAL_IDENTITY_UNBOUND`，同名账号也不会自动关联。

LDAP 用户先登录本地账号，再向 `POST /api/v1/account/bindings/ldap` 提交 `providerId`、目录 `account` 和 `password`，可附当前 `tenantCode`。验证成功返回 201，后续通过 `/api/v1/auth/ldap` 登录。本人在 `/api/v1/account/bindings` 查询绑定或按标识解绑。

OAuth 依次读取 `name`、`nick`，LDAP 读取 `nameAttr`。去除首尾空白后，空值和与外部标识相同的候选姓名均无效。没有可用姓名时，绑定和查询返回的 `externalName` 均为空字符串，账户绑定页显示 `—`。

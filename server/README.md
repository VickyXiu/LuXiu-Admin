# LuXiu .NET 后端

在 Windows PowerShell 7 下进入 `server`，使用 .NET SDK 10。四个工程分别提供平台底座、企业业务、Web 宿主与 xUnit 集成测试。项目与历史数据库相互独立，请使用专属数据库。

## 工程与目录

生产工程保持单向依赖 `LuXiu.Web.Entry → LuXiu.Application → LuXiu.Core`。平台能力和企业业务各自在所属工程中维护完整模块。

| 工程 | 职责与入口 |
| --- | --- |
| `src/LuXiu.Core` | 七个平台模块。`Entity/Base` 与 `Enum` 存放公共基类和通用枚举。`SqlSugar` 负责存储、过滤与迁移，`EventBus` 和 `Locking` 提供事件与锁，`Localization`、`SeedData` 和 `Infrastructure` 提供本地化、基础种子、数据库路由、身份与权限上下文等公共设施 |
| `src/LuXiu.Application` | 协作办理、报表与打印等企业业务。`Infrastructure/BusinessModules.cs` 注册业务服务与平台扩展点，`Infrastructure/ApplicationSchema.cs` 组合主库与独立租户库的迁移计划 |
| `src/LuXiu.Web.Entry` | `Program.cs` 启动宿主，`Infrastructure` 装配依赖、认证、异常处理和 OpenAPI，`Hubs` 提供实时通信。`WebApiRegistration` 通过 `AddApplicationPart` 依次注册 Core 和 Application 的控制器并加载三个源工程的 XML 注释 |
| `tests/LuXiu.Tests` | 领域单测、HTTP 契约、隔离数据库升级与业务回归 |

### 根菜单与模块对照

**一个根菜单 = 一个模块**。下表列出全部内置分组，工作台 `/home` 和个人账户 `/account` 保留为全局顶层入口。实际导航按作用域和用户授权裁剪，分组本身不授予页面或按钮权限。

| 根菜单 | 模块（相对 `src/`） | 页面 |
| --- | --- | --- |
| 平台运营 | `LuXiu.Core/Modules/Tenancy` | 租户管理、租户套餐 |
| 组织与权限 | `LuXiu.Core/Modules/Organization` | 组织架构、岗位管理、角色管理、账号管理 |
| 系统配置 | `LuXiu.Core/Modules/Configuration` | 菜单管理、字典管理、多语言管理、翻译词条、参数配置、品牌设置、行政区划、认证集成 |
| 文件与存储 | `LuXiu.Core/Modules/File` | 对象存储、文件资料 |
| 审计与运维 | `LuXiu.Core/Modules/Operations` | 审计中心、运行日志、运维监控、定时任务、在线用户、缓存监控、接口文档 |
| 开放接口 | `LuXiu.Core/Modules/OpenApi` | 开放应用、调用记录 |
| 开发工具 | `LuXiu.Core/Modules/Devtools` | 代码生成器、表单构建器、图标库 |
| 协作办理 | `LuXiu.Application/Modules/Collaboration` | 公告管理、站内消息中心、通知规则 |
| 报表与打印 | `LuXiu.Application/Modules/Reporting` | 数据集目录、统计报表、打印模板 |
| OA 审批 | `LuXiu.Application/Modules/Oa` | 发起申请、我的申请、审批中心、流程管理 |

平台是默认租户。仅平台运营分组、租户管理、租户套餐及其管理按钮使用 PLATFORM，其他入口使用 COMMON。只有 platform.tenants.* 和 platform.packages.* 是平台运营专属权限。新结构面向空库初始化，不迁移旧表、旧权限或旧路由。

### 新增模块

1. 平台通用能力放入 `src/LuXiu.Core/Modules/`。OA、HR、CRM 等企业业务直接在 `src/LuXiu.Application/Modules/` 下与 `Collaboration`、`Reporting` 并列。两层使用相同结构。

    ```text
    Modules/<模块>/
    ├── Api/       HTTP 控制器和路由
    ├── Domain/    纯业务规则与状态机
    ├── Dto/       请求和响应模型
    ├── Entity/    模块所属的数据表实体
    ├── Enum/      有专属枚举时创建
    └── Services/  服务、事件处理器和任务调度
    ```

2. 控制器继承 `Api`，声明路由与 `RequirePermission`。平台服务在宿主 `Infrastructure/ServiceRegistration.cs` 注册，业务服务在 `BusinessModules` 注册。平台调用上层业务时，在 Core 定义接口，由 Application 提供实现。例如 `INoticeSchedule` 对接预约公告，`IFileReference` 对接公告附件。开放组织和用户读接口归 OpenApi，`POST /api/v1/open/notices` 归 Collaboration。
3. 租户实体继承 `EntityBaseTenant`，经 `Access.Current` 访问。平台可编辑实体继承 `EntityBase`，仅追加的历史记录使用 `EntityBaseId` 并显式记录时间与主体。业务种子通过 [IModuleSeed](src/LuXiu.Core/SqlSugar/Migrations/ISchemaPlan.cs) 分别实现平台初始化 `Apply`、新企业开户 `CopyTo` 和既有企业升级 `UpgradeTenant`。新增页面时在 `MenuSeed` 补齐页面与权限，更新新库分组映射，并为存量库追加迁移，保持历史版本定义不变。
4. 在 `ErrorCodes`、`ErrorCatalog` 登记语义码、HTTP 状态和中英文模板，动态参数用 `Fault.Details`。公开类型、字段和方法使用中文 XML 文档。验收覆盖主库、独立租户、越权拒绝、旧库升级和接口回归。
5. 长期模块边界纪律：跨模块联动一律通过公开服务、Core 抽象接口或 `EventBus` 完成，禁止跨模块直接写入其他模块的实体表；租户个性化的菜单名称、排序和显隐保存在本租户的 `sys_menu` 记录中，不因单个租户微调而破坏标准根菜单与模块的一一对应。

## 审计主体与接口文档

`EntityBase` 的 `createdByType` 和 `updatedByType` 由服务端写入。普通用户为 `USER`，系统初始化和任务执行为 `SYSTEM`。开放应用通过认证后，应用层可调用 `Database.SetActor(OpenApiApp)` 标记为 `OPEN_API`。更新时保留创建主体。旧表首次补列时，历史记录统一使用默认值 `USER`，不推断历史操作者。`sys_audit_log` 继承 `EntityBaseTenantId`。迁移 `20261223_001` 在主库和独立库新增四个可空的客户端信息列。

`OnlineUser` 和 `AuditLog` 均返回只读字段 `browser`、`operatingSystem`、`ipRegion`、`isIntranet`。会话保留登录时的快照，审计记录每次操作的客户端信息。UAParser 读取最长 512 字符的 User-Agent。IP2Region.Net 根据连接地址离线查找地区，回环和内网地址返回 `isIntranet = true` 和 `ipRegion = "内网"`。缺少地址或地址未指定时两者均为 null。客户端信息用于展示，权限校验仍按原始 IP 访问策略执行。

发布包中的 `IP2Region/` 应包含[上游离线数据文件](https://github.com/lionsoul2014/ip2region/tree/master/data) `ip2region_v4.xdb`、`ip2region_v6.xdb` 和许可证。更新时替换 `src/LuXiu.Core/IP2Region/` 内的数据文件并重新发布，运行时不请求外部服务。

宿主使用 Serilog 输出控制台和 `Storage.Directory/logs/host-*.json`。按天及单文件大小滚动，`Serilog:FileSizeLimit` 为 32MB，`Serilog:RetentionDays` 为 14 天。`Testing` 环境不启用文件日志。

三个源工程在构建时生成 XML 文档，发布时请保留与程序集同名的 XML 文件。Swagger 在 `/swagger` 展示接口和模型说明，原始文档位于 `/swagger/v1/swagger.json`。新增接口和模型时，请同步填写中文 XML 摘要及字段说明。

## 领域规则与版本升级

包含状态流转、权限边界或口径计算的模块，必须在所属模块的 `Domain/` 中编写纯规则并配独立单测。`Services/` 中的服务负责加载数据、获取时钟、编排事务和处理事件，规则只接收必要的值、快照或集合。示例见 `NoticeFlow`、`ExpiryCalendar`、`DictionaryRules` 和 `OrganizationRules`。控制器与后台任务复用同一套规则。

启动时在同一命名空间按锁串行检查迁移，只有授权写库后才执行结构升级与种子初始化。主库和每个独立租户库分别保存 `sys_schema_migration`，共享库租户使用主库账本。新建或重新启用独立租户时也执行升级。基线记录、审计主体补列、事务发件箱分别登记为 `20261216_001` 到 `003`，主库另外登记任务历史 `004`。

`ApplicationSchema.For` 在主库登记 28 步、独立租户库登记 20 步。`20261229_001` 在两类物理库按批升级旧审批单号。新单号由 `OA-`、上海日期 `yyyyMMdd`、连字符和 12 位独立随机码组成。迁移按原创建时间生成单号，仅同步匹配同租户实例的审批通知摘要前缀。可重复执行，详见[迁移规则](../wiki/foundation/backend-and-data.md)。

`20261229_002` 在主库和独立库为 `sys_interface_pack` 增加可空的 `seed_snapshot`（`longtext`）。开启种子初始化后，`LanguageSeed.Apply` 才按租户合并内置词条。结构迁移完成不代表语言包内容已经升级。

新增迁移时实现 `ISchemaMigration`（参见 `src/LuXiu.Core/SqlSugar/Migrations`），并在 `ApplicationSchema.For` 按适用库追加新版本。保留已发布的基线表清单、版本、名称及变更声明。校验和覆盖版本、名称与 `Definition`，请在声明中包含完整脚本或相应变更内容。执行前校验账本顺序和校验和，发现未知版本、缺口或校验不符时停止升级。DDL 必须可重复执行，数据变更在本地事务内进行。修复失败原因后重启即可从未登记步骤续跑。

## 事件与任务运行

在业务库的 `Store.Atomic` 内调用 `IEventPublisher.Publish`。事件与业务数据一起写入，提交后向内存通道或 Redis List 发送事件指针。消费者按对应租户读库，处理成功时在同一事务内删除 `sys_event_outbox` 记录。进程重启或丢失队列信号时，每 30 秒按库补取最多 100 条未完成事件。失败后依次等待 100、200、400 毫秒再试，四次失败后记录错误日志并保留死信。排障时按事件 ID 核对死信与业务状态，避免重复外部副作用。

新事件需实现 `IDomainEvent`，并通过 `EventRegistration` 的 `Subscribe` 注册 `IEventHandler<T>`。事件名称须唯一且版本兼容。处理器访问数据库时使用传入的存储，外部操作应支持幂等重试。测试环境可等待 `EventPump.DrainAsync()` 完成投递。字典与多语言共用缓存版本，事件消费后各节点按新版本读取。

手动和自动执行共用任务锁。多节点必须共享 Redis 命名空间，租约有效期为 60 秒，每 20 秒续期一次，续期与释放都会校验持有者。Redis 故障时拒绝执行，单进程内存模式使用进程锁。拥有 `ops.view` 的账号可调用 `GET /api/v1/ops/tasks/{id}/logs` 分页查看执行历史，通过 `traceId` 联查审计。抢锁失败返回 409 并记录 `SKIPPED_LOCKED`。

## 启动配置与覆盖顺序

原 Java 配置与当前配置的逐项对照见[配置迁移对照表](配置迁移对照.md)。

`src/LuXiu.Web.Entry/` 下的公共文件与三份本机环境文件使用 .NET 支持的 `//` 中文注释，三份环境文件只覆盖本机差异，其他设置继承公共配置。默认主库为 MySQL（`DataSource:DbType=0`），端口 3306。Redis 默认使用单实例，端口 6379。下表为本机联调的配置，固定库名沿用原 Java 项目的环境命名。

| 文件 | 主库 | Redis 命名空间 | 默认 HTTP 监听 | 首次创建平台超管的密码 |
| --- | --- | --- | --- | --- |
| `appsettings.json` | `luxiu` | `luxiu:prod` | `127.0.0.1:9180` | 独立注入 |
| `appsettings.Development.json` | `luxiu_dev` | `luxiu:dev` | `127.0.0.1:5180` | 开发初始密码 |
| `appsettings.Testing.json` | `luxiu_test` | `luxiu:test` | `127.0.0.1:8180` | 独立注入 |
| `appsettings.Production.json` | `luxiu` | `luxiu:prod` | `127.0.0.1:9180` | 独立注入 |

**首次启动前核对目标实例和库的归属。** 开发环境默认会在目标库执行版本迁移与补种。沿用库名不代表旧库结构兼容，不能直接指向旧 Java 库。已有同名库时，应使用独立实例或通过 `DataSource__Url` 指向已确认的专属库。更改连接配置不会复制数据或重命名旧库。

配置从低到高按以下顺序覆盖。

1. `appsettings.json`。未指定环境时，ASP.NET Core 默认采用 Production。VS 的启动配置指定 Development。
2. `appsettings.{Environment}.json`。使用完整环境名 Development、Testing 或 Production，注意区分大小写的文件系统。
3. 环境变量使用双下划线，例如 `DataSource__Password`、`Jwt__Secret` 和 `Bootstrap__Password`。
4. 命令行覆盖同名键，例如 `--Server:Port=5181`。VS 启动地址、`ASPNETCORE_URLS`、`--urls` 或宿主 HTTP/HTTPS 端口已指定时，优先使用宿主地址，不再组合 `Server:Address` 和 `Server:Port`。修改 VS 监听地址时同步检查 `Properties/launchSettings.json`。

数组按索引合并。删除本层对应键可继承上一层的值。显式空字符串会覆盖上一层。配置文件修改后请重启宿主。旧完整连接串的兼容规则见下文。

| 配置 | 留空或使用默认值时的行为 |
| --- | --- |
| `Storage:Directory` | 公共默认 `data`，本机三个环境分别指定独立目录。相对路径从程序输出目录解析，与启动时的工作目录无关。自动创建数据目录及 `keys` 密钥环目录，`files` 在首次写入时创建 |
| `DataSource:DbType` | 默认 `0`（MySQL）。切换类型时同步修改 `DataSource:Url`。仅识别 `DataSource__DbType` 形式的数据库类型环境变量，升级时须同步更新启动脚本。公共配置按 0 MySQL、1 SQL Server、2 SQLite、3 Oracle、4 PostgreSQL 分列五条独立的带注释 `Url` 示例。五条之外另有一条生效的 MySQL `Url`，切换时仅替换该值 |
| `DataSource:Url` | 填写 .NET 驱动连接参数，省略账号和密码。库名及服务名随环境变化。Oracle 示例中的服务名须与实际服务一致。SQLite 下留空或填 `Data Source=data/main.db` 时跟随数据根目录，其他相对路径从程序输出目录解析 |
| `DataSource:Username` | 公共文件留空，三份受忽略文件暂用相同的本机连接身份，实际部署独立授权。使用 SQL Server 集成认证时清空此项和密码，并在 Url 加入 `Integrated Security=True` |
| `DataSource:Password` | 本机联调用受忽略的环境文件，发布时使用环境变量。分号等字符由驱动处理，JSON 中的引号和反斜杠按 JSON 规则转义。SQLite 忽略账号和密码 |
| `Jwt:Secret` | 公共配置留空。生产必须注入至少 32 字符的独立随机密钥。开发和测试若显式留空或长度不足，使用进程级随机密钥，重启后旧登录失效 |
| `Bootstrap:Account` | 平台超级管理员登录名，1 至 64 字符，首位为英文字母或数字，其余可含英文字母、数字、下划线、点和短横线。环境变量为 `Bootstrap__Account` |
| `Bootstrap:RealName` | 姓名，去除首尾空白后 1 至 64 字符。环境变量为 `Bootstrap__RealName` |
| `Bootstrap:Password` | 公共配置留空。首次创建时由本机开发配置或 `Bootstrap__Password` 提供，须符合平台生效的最小密码长度，最长 128 字符 |
| `Bootstrap:Gender` | 首次创建时可选，省略或留空为 0 未知，1 男、2 女。其余可选资料为 `NickName`、`Phone`、`Email`、`Avatar`，留空不设，例如可用 `Bootstrap__NickName` 覆盖昵称 |
| `Bootstrap:PlatformName` | 首次创建平台时的名称。公共配置保留标题 `PlatformTitle`。可用 `Bootstrap__PlatformViceTitle` 和 `Bootstrap__PlatformWatermark` 指定副标题和水印，缺省为空 |
| `Web:Origins` | 浏览器来源白名单。发信链接由当前租户参数 `web.public_origin` 单独控制 |

### 生产端口与前端来源

Production 默认监听 `http://127.0.0.1:9180`。公共文件也使用 9180，未指定环境时按 Production 启动。VS 的 Development 配置仍为 5180，Testing 为 8180。变更后核对反向代理上游、健康检查 `/health`、环境变量与服务启动参数。显式指定的监听地址或端口会覆盖默认值。

本机 Production 允许 `http://127.0.0.1:5175`，仅适用于同机联调。生产前端默认端口为 5175。建议由前端所在站点将 `/api/` 和 `/hubs/` 反向代理到后端，同机部署的上游为 `http://127.0.0.1:9180`，实时连接需要转发 WebSocket。浏览器同源访问时 `Web:Origins` 保持空值。跨域直连时只填写浏览器实际使用的完整来源，例如 `Web__Origins=https://portal.example.com:5175`。如外层网关通过标准 HTTPS 端口对外提供页面，来源应写 `https://portal.example.com`。请核对旧 `Cors__Origins__0` 数组覆盖，并按需将当前租户参数 `web.public_origin` 设置为实际前端访问地址。它仅用于生成邮件链接。

### 首次启动和版本维护

`Database:Initialization` 分开控制普通启动、预检及一次性维护。公共配置和测试配置默认关闭四项写入许可，生产仅开启 `InitializeTables` 和 `InitializeSeedData`，需显式授权维护才写入。开发环境开启 `AutoUpgrade`、`CreateDatabase`、`InitializeTables` 和 `InitializeSeedData`。仅 MySQL 主库支持缺库时自动创建，其他数据库与独立租户库请先准备好空库。检测到无 .NET 迁移账本的旧 `sys_` 表时停止初始化，不要删除表来绕过检查。

公共配置中的 `Server:DevelopmentPort` 和 `Server:TestingPort` 仅用于缺少对应环境端口设置时选择监听端口。缺少非生产环境文件时，启动前仍需显式指定隔离的数据库和 Redis 目标，不要沿用生产连接。

生产普通启动只读校验迁移版本与表列。首次部署务必先确认专属空库、隔离 Redis、密钥环和初始密码。按上文注入配置后，可为一次维护进程追加 `--Database:Initialization:ExitAfterInitialization=true --Database:Initialization:InitializeTables=true --Database:Initialization:InitializeSeedData=true`，确认成功退出后去掉参数再运行服务。`PreviewOnly=true` 优先级最高，只检查现有库的版本和结构并退出。详细预算、各驱动差异及环境值见[配置迁移对照表](配置迁移对照.md)。

本机目录按环境分开，开发用 `E:/LuXiuData/dev`，测试用 `E:/CodexTempProjects/scratch/LuXiu/test`，生产模式联调用 `E:/LuXiuData/prod`。每个环境的 `Storage.Directory` 下分别放置 `keys`、`files`、`runtime-logs` 和 `mail`。默认仅捕获邮件，切换 SMTP 后不写入捕获目录。运行日志作用域分别为 `dev-db-v3`、`test-db-v2`、`prod-db-v2`。更换物理库时更换作用域和日志目录。

**旧实例升级前必须核对密钥环。** 如果原来使用输出目录下的 `data/keys`，请在启动前把 `Storage__Directory` 指向原来的数据根目录。使用空白新密钥环会使旧密文无法解密。从旧版 .NET 升级且需继续访问原文件时，请将 `Files__Root` 指回原位置，设为空字符串时跟随 `Storage__Directory/files`。旧 Java 仍在使用这些目录或同名 Redis 前缀时，请先配置独立目录和命名空间。配置变更不会搬迁数据、重放旧 Java 队列或清理旧 Redis 键。

### Visual Studio 与本机 MySQL

VS 使用 `Properties/launchSettings.json` 指定的 Development 环境。按 F5 时以 `src/LuXiu.Web.Entry` 为内容根目录，先读取 `appsettings.json`，再读取该目录的 `appsettings.Development.json`。主库连接直接取开发文件的 `DataSource.Url`、`Username`、`Password`。环境变量和命令行仍可覆盖。三份环境文件都含本机连接信息，只保留在工作区。根 Git 忽略规则精确匹配宿主目录内这三个路径，构建、测试与发布均不复制它们，切勿强制加入版本控制。

### 干净检出及正式发布

通用包只带 `appsettings.json`。干净检出无需三份本机环境文件即可构建、发布与执行隔离测试。集成测试宿主使用测试输出目录和临时测试配置。发布到全新空目录，避免旧目录残留的环境文件被宿主读取。

- 本机联调可按公共文件的同一结构准备所选环境的配置，或显式设置环境变量。三个环境临时共用同一 MySQL 实例和连接身份，只有数据库名不同。该约定不适用于真实生产。请先确认目标实例中不存在旧 Java 同名库。
- 实际部署在内容根目录提供部署方自己的对应环境配置，或设置 `DataSource__Url`、`DataSource__Username`、`DataSource__Password`、`Redis__Host`、`Redis__Namespace`、`Jwt__Secret`。Redis 按需提供认证，生产必须使用独立签名密钥。首次空库补种时单独注入 `Bootstrap__Password`。测试签名密钥留空时进程重启后需重新登录。
- 按环境单独设置 `Storage__Directory`、`Files__Root`、`RuntimeLog__SpoolDirectory`、`RuntimeLog__Scope`，确认目录权限。多节点在同一环境内共享密钥环，每个节点使用不同的 `SnowId__WorkerId`。独立部署另核对 `Web__Origins`，再到当前租户参数设置 `web.public_origin` 和 SMTP 发件信息。
- 通用包默认关闭所有初始化授权。首次生产维护需要预先创建专属空库，显式开启建表、种子和维护退出开关。已有库普通启动只检查结构，不凭环境名称授权写入。测试库也须预先就绪。

开发和测试启动时，宿主会在建立连接之前检查主库和缓存目标。仅加载公共文件时，开发与测试仍分别回退到 5180 和 8180。缺少相应环境配置时，应显式提供 `DataSource__Url` 与 `Redis__Namespace` 以及环境所需的其余配置，避免继承生产目标。独立 SQLite 或内存缓存模式按各自实际依赖检查。

**旧连接串优先**。只要 `ConnectionStrings:Main`（环境变量 `ConnectionStrings__Main`）非空，程序就使用这条完整连接串，忽略整个 `DataSource` 段。改用分字段配置时，请先移除旧连接串，包括环境文件和部署环境中的覆盖值。

三份本机环境配置均显式指定 Redis 回环地址。通用包的 Redis 主机留空，必须指定 `Redis__Host` 或完整连接串。Redis 推荐分别设置 `Redis:Host`、`Port`、`Username`、`Password`。默认账号可留空用户名，无认证时密码留空。`Timeout` 对应同步与异步命令，`ConnectTimeout` 对应建连，均默认 `3s`，也可填 `3000ms`。主连接与 SignalR 共享这些选项。旧 `Redis__Connection` 非空时整串优先，忽略上述六项，`Redis__Namespace` 仍独立生效。使用 TLS、多端点等高级选项时可继续使用完整连接串。

### 发号器与节点租约

应用、代码生成模板和 SqlSugar 内部发号共用 Yitter.IdGenerator。公共配置 `SnowId` 定义四项设置，环境变量使用 `SnowId__` 加字段名。

| 字段 | 默认值 | 约束 |
| --- | --- | --- |
| `WorkerId` | 1 | 节点号从 0 到 2 的节点位数次方减 1，默认 0 至 63 |
| `WorkerIdBitLength` | 6 | 节点位数 1 至 15 |
| `SeqBitLength` | 6 | 序列位数 3 至 21，与节点位数之和最多 22 |
| `WorkerPrefix` | snowid | 同一集群固定一致。仅用英文字母、数字、点、短横线或下划线，禁用 dict、lang、permission、session、lock |

每个实例必须使用不同的节点号，并共享 Redis 实例、命名空间、发号前缀及位分配。启动时先抢占 `{Redis.Namespace}:{SnowId.WorkerPrefix}:worker:{WorkerId}`，再执行迁移和补种。租约有效 60 秒，每 20 秒续期。续期和正常释放均比对完整租约值（随机令牌、机器名、进程号、UTC 启动时间）。续期失败或失去所有权时记录错误并请求停机。内存模式只在同一进程共享发号序列，不能用于多进程协调。

同机异常退出后可立即重启。仅当机器名匹配且确认原进程已退出或进程号已被复用时，Redis 才会原子比对旧值并替换租约。原进程仍在运行、异机、旧格式、无法确认进程状态、租约已易主或 Redis 不可用时，启动仍会被拒绝。异机或旧格式残留需等租约到期。不同主机或独立 PID 命名空间的容器应使用不同机器名，以免误判为同机。

切换发号器前停止旧实例，避免两代算法混用。已有主键保持不变，跨算法的新旧 ID 大小不代表创建先后。切勿在线更改位分配或通过修改前缀绕过冲突检查。迁移时将 `Snowflake__WorkerId` 改为 `SnowId__WorkerId`，保留原编号，文件中的旧段名也应同步改为 `SnowId`。新旧键按配置源优先级读取，旧环境变量可覆盖新文件中的默认值。同一来源同时指定不同编号会拒绝启动。仍使用旧键或旧连接串时宿主会提示，不输出连接口令。

`Files:Root` 可指定私有文件目录。留空使用 `Storage:Directory` 下的 `files`。两个目录的相对路径都从程序输出目录解析。修改根目录前须另行安排已存文件，不要直接接入旧系统目录。

如需继续使用原 SQLite 数据，请在当前环境配置中同时设置 `DataSource:DbType=2` 和 `DataSource:Url=Data Source=data/main.db`，保持原数据目录不变。切换数据库不会自动迁移数据。

本机 Redis 监听 `127.0.0.1:6379` 时，用 VS 打开 `LuXiu.sln`，选 `LuXiu.Web.Entry` 为启动项目，按 F5 直接打开 [Swagger UI](http://127.0.0.1:5180/swagger)。首次使用空库时读取开发配置中的初始化密码。首次使用后应及时修改密码。**开发密钥与开发密码切勿用于生产。** 生产部署应选择 Production 环境，通过环境变量注入密钥和首次初始化密码。

Development 的 Redis 命名空间为 `luxiu:dev`，此前带 `:v1` 的环境均需核对。切换后需重新登录，旧键不迁移、不清理。已设置 `Redis__Namespace` 或命令行覆盖时，请自行同步原值。保留原数据库、签名密钥、密钥环和 Redis 会话时，重启宿主后可继续使用有效登录。从旧版随机密钥或其他 Redis 命名空间切换过来时需要重新登录。单进程开发可设置 `Redis__InMemory=true`，此模式下重启会丢失会话。生产或需跨构建保留数据时，请将 `Storage__Directory` 指向持久化绝对路径，避免清理输出目录时丢失数据。

宿主按内容根目录查找配置。开发时直接运行 DLL 应将 `--contentRoot` 指向项目源码目录。生产发布从发布目录加载配置，生产私密值使用环境变量注入。

## 本机启动

以下命令从 `server/` 构建并直接启动 Development 宿主，使用本机 MySQL 和 Redis。请先核对开发库归属，本机开发环境文件已配置连接时无需重复设置环境变量。地址或库名与默认值不同时，再设置 `DataSource__Url`。平台租户为 `100000000000000`。示例将数据根目录和密钥环放在构建产物目录之外，文件上传位置由 `Files:Root` 独立决定。首次创建平台租户时，使用 `Bootstrap__Account`、`Bootstrap__RealName` 和 `Bootstrap__Password` 设置平台超级管理员的账号、姓名和密码。账号和姓名去除首尾空白后须为 1 至 64 个字符，环境文件省略的项继承公共配置。必填项缺失或无效时只报告配置键，回滚该次种子事务。平台租户已存在时，重启或修改这些配置都不会重命名账号、修改姓名、重置密码或增建超管。已有环境继续使用原账号登录。租户管理员和普通用户不受影响。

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

如果第一次建库在管理员创建前中断，请重新设置 `Bootstrap__Password` 再启动。使用 Ctrl+C 停止宿主。默认地址为 [Swagger UI](http://127.0.0.1:5180/swagger)，[OpenAPI 文档](http://127.0.0.1:5180/swagger/v1/swagger.json) 提供完整契约。使用 `POST /api/v1/auth/login` 提交 `account`、`password`、开启验证码时的 `captchaId` 和 `captchaCode` 及可选 `tenantId`，在 Swagger 的 Authorize 中填入响应的 `data.accessToken`。首次设密使用 `PUT /api/v1/account/password`，切换使用 `POST /api/v1/auth/change-tenant`。切换和改密后使用新令牌。访问令牌有效期为两小时。

## 图形验证码与轮换续期

- 登录前从 `GET /api/v1/auth/tenant-branding?tenantCode=...` 读取 `captchaEnabled`、`captchaMode`、`siteKey` 和 `loginBackground`。`captcha.enabled` 初值为 1，`captcha.mode` 初值为 `ARITHMETIC`（数字计算）。升级仅调整未人工修改的内置滑块默认值，保留管理员选择的模式。本地挑战由 `GET /api/v1/auth/captcha?tenantCode=...` 签发，返回模式、`captchaId`、图片 Data URL 和 `expiresIn`。默认有效 120 秒，每个直连来源 IP 默认每 60 秒可签发 60 次，超限返回 429。反向代理下同一出口共享额度。
- `SLIDE` 为可选滑块拼图模式。用 `backgroundWidth/Height` 和 `sliderWidth/Height` 对应原图尺寸，拼块在 `sliderY` 高度水平移动。向 `POST /api/v1/auth/captcha/verify?tenantCode=...` 提交 `{captchaId, tracks:[{x,y,t}]}`。以按下时为原点，记录原图像素整数位移及相对毫秒时间，保留实际纵向移动，10～1200 点，时长至少 300 毫秒。拼图校验机会仅一次。通过后把响应的 `captchaId` 和 `captchaCode` 一起提交登录，凭证最多有效 60 秒且仅可消费一次。
- `ANIMATED` 为四位动态 GIF，答案不区分大小写。`ARITHMETIC` 为动态 GIF 个位数加减算式，填写计算结果（最多两位数）。两者直接提交 `captchaId` 和 `captchaCode` 登录。各步骤应使用相同租户，失败后重新取题。`TURNSTILE` 使用 Cloudflare 组件，将验证结果作为 `challengeResponse` 提交登录。
- `POST /api/v1/site-settings/login-background` 上传公开图片（表单 `file`，PNG/JPEG/WebP，最大 5 MiB）。将返回的 `loginBackground` 随版本和其余品牌字段一起 PUT 到 `/api/v1/site-settings`，传 null 解除关联。登录及切换租户返回的 `user.watermarkConfig`、`GET /api/v1/auth/me` 的 `watermarkConfig` 含 `enabled`、`gapX`、`gapY`、`opacity`（百分比）和 `fontSize`，由当前租户的 `watermark.*` 参数控制。
- 登录、切换租户和改密都返回 `accessToken`、`expiresIn`、`refreshToken`、`refreshExpiresIn`。向 `POST /api/v1/auth/refresh` 提交包含 `refreshToken` 的 JSON 对象即可换取下一对令牌，两个有效期字段均以秒计。每次换发重新计算刷新令牌的七天有效期。
- 客户端同一会话只能同时发起一次续期，并须一起替换两枚令牌。重复使用已轮换的刷新令牌会吊销该会话。登录、切换租户与改密会生成新的会话编号，旧会话的刷新令牌不能影响新会话。登出、停用或到期后须重新登录。
- Redis 模式使用原子命令 `GETDEL` 消费验证码，需 Redis 6.2 或以上版本。Redis 和内存会话只保留当前刷新令牌的摘要。升级时 `sys_tenant` 会新增可空的 `session_stamp` 列，用于停用和过期后的失效控制。旧版会话格式不兼容，升级后请重新登录。重启后继续使用 Redis 会话需要保留签名密钥和 Data Protection 密钥环。

## 配置与隔离

- 默认主库为 MySQL（`127.0.0.1:3306`），库名见环境表。`Storage__Directory` 用于文件、密钥环和可选的 SQLite 数据库。未指定目录时使用宿主输出目录下的 `data`。SQLite 的独立租户使用 `tenantType=2`、`dbType=2` 和唯一的字母数字、下划线或短横线 `configId`，连接留空即可。文件固定为 `tenant-<configId>.db`。租户创建后不支持在线迁库。
- 外部主库通过 `DataSource__DbType`、`DataSource__Url`、`DataSource__Username` 和 `DataSource__Password` 设置。数据库类型依次为 MySQL 0、SQL Server 1、SQLite 2、Oracle 3、PostgreSQL 4。外部独立库须预先建库，提供 `connection` 与可选 `slaveConnections`（由连接字符串组成的 JSON 数组文本）。库连接加密存储，回读为掩码。SQLite 不接从库。请备份和保护数据目录中的 `keys` 密钥环，多节点应共享密钥环。本轮验收使用本机 MySQL。
- 生产环境要求 `Jwt__Secret` 至少 32 字符，并使用真实 Redis 和独立的 `Redis__Namespace`。多节点共享签名密钥、Redis 命名空间及数据库，并分配不同的 `SnowId__WorkerId`（默认 0 至 63）。仅 Development 或 Testing 允许 `Redis__InMemory=true` 单进程模式。Development 使用本机开发专用密钥。
- `Branding__AllowTenantSelect` 控制未匹配域名时是否展示租户下拉，默认开启。开发和测试的 `Web__Origins` 默认允许 `http://127.0.0.1:5173,http://127.0.0.1:5174`，生产需按实际来源填写。使用 localhost 时也应显式加入。仍支持旧 `Cors__Origins__0` 等数组覆盖。
- 超管可以直接切换到已启用且未到期的租户。普通多租户用户需显式配置 `Memberships__<归属用户ID>__<目标租户ID>` 为该租户账号 ID，目标账号状态和权限将重新读取。普通账号不会凭相同用户名获得其他租户权限。
- 租户管理员与员工创建时，若未指定密码，请在响应中一次性保存 `initialPassword` 并首次登录改密。重置密码接口的随机密码字段为 `temporaryPassword`。请勿将密码写入源码或日志。

## 工作台、通知与公告

启动时主库与启用的独立租户库会创建公告、回执、通知和常用应用四张表，主库租户表增加可空的 `expiry_updated_at`。仅在已有企业的截止时间实际改变时记录该字段，不根据普通编辑时间推断历史续期。到期卡片与清单按上海日历日差计算，0 至 7 日和 0 至 30 日都包含边界，负值计入已过期。登录有效性仍按实际截止时刻检查。

公告管理角色需要 `notice.view` 及具体动作权限。指定人员的回执分母按有效人员去重。notice.audience_mode 选择实时归属或受众快照，notice.audience_children 控制是否展开下级部门。动态受众不提供固定分母。工作台直接统计当前可办理的事项，列表只展示前 8 条。打开自动回执公告和主动确认手动回执公告均保留首次时间。通知已读与业务办结独立。

预约服务默认每 1 秒检查已启用且有效的企业，每轮每家最多处理 100 条。到期时重新检查发布人和受众。错过预约超过 5 分钟、发布人失去权限或受众失效时，转为 `RECONFIRM` 等待发布人核对。多实例通过任务锁和公告版本条件更新防止重复发布。发布与撤回事件随公告更新提交，站内通知异步分发或关闭。

## 基础配置与文件

### 租户数据边界

平台和企业均使用当前租户的菜单、字典、参数、语种、区划、存储、通知与业务表。共享库按 tenant_id 隔离，独立库使用同一套业务表。开户时复制平台当前基础数据，重新分配 ID 并映射父级和引用。仅复制获授权的 COMMON 菜单。授权变更按编码补入缺项或停用已撤权的内置项，保留本地改名、排序及非内置菜单。

启用启动写入且打开 `InitializeSeedData` 时，`Bootstrap` 对平台及所有启用的共享库、独立库企业执行 `DictionarySeed.Apply`。逐一检查 81 组内置字典（含 69 组枚举），缺组时创建类型和初始项。已有组仅为系统枚举按类型和值补缺项，保留可维护字典的增删改。只有新增类型或选项时，才在事务提交后通过 `revision.Invalidate(db.Owner)` 刷新对应数据域的字典缓存版本。

新增的管理配置 13 组、OA 19 组和协作、任务、开发与打印 10 组共 42 组，全部是双语只读枚举，无默认项。`Dictionaries` 除 Core 外还扫描带 `DictionarySource` 标记的业务程序集。`TenantSnapshot` 在开户时复制字典类型并重映射字典项关联。完整编码与取值见[字典清单](../wiki/modules/system-config.md)。

[工程铁律二.1](../AGENTS.md) 要求空库初始化优先。架构、表结构、菜单、字典、参数、词条包与业务种子变更必须先保证平台从零表零数据直接初始化，再验证 `TenantSnapshot` 可完成共享库和独立库开户。同步覆盖两类既有企业的幂等升级，保护租户自定义项并刷新相关缓存。空库初始化和存量升级均须有验证。

开户后配置各自维护。敏感值、回调地址、邮件目录和公开来源需要单独配置，新租户使用本地存储、CAPTURE 邮件和本地验证码。多节点共享数据保护密钥目录、文件根目录与 Redis 命名空间，不同环境使用独立目录和命名空间。

客户端切换租户后重新读取菜单与各项 ID。菜单、参数、存储及审计分别使用 /api/v1/menus、/api/v1/parameters、/api/v1/storage-configs 和 /api/v1/audit。文件与公告归属组织使用 orgId。匿名品牌、验证码和语种请求应使用一致的域名或 tenantCode，未指定目标时使用平台。

### 企业策略与本地化

- 启用种子初始化以创建平台根组织、权限按钮、参数和内置语种。各租户独立维护界面词条包。
- 平台和启用的共享库、独立库企业由 `InterfacePackSeed` 分别合并发布包与草稿。`InterfaceTexts.json` 中简体中文与英文各 3209 键。`InterfacePackUpgrade20261229.json` 帮助识别无快照且已手动发布的旧包。保留自定义译文、主动删除和未发布修改，提交后按租户刷新缓存。只补快照不改变发布版本或缓存版本。新企业复制平台语种、词条包及快照，详见[内置语言包升级](../wiki/modules/system-config.md)。
- 平台 40 个内置路由都有图标。新企业按授权复制，既有企业只升级现存内置菜单的指定空图标或原图标，保留自定义值，详见[12 个路由的修复规则](../wiki/modules/iam-and-tenant.md)。
- 员工角色分配、重置密码、解锁分别支持 `user.assign`、`user.reset_password`、`user.unlock`，保留 `user.manage`。单独授权按钮可显示员工入口并在数据范围内读列表和选项，不授予员工创建或导出。账号会话入口须具备 `user.sessions`。具备该权限者可以读取本人会话并以 `isCurrent` 识别当前连接，不能通过该入口下线本人。查询其他账号仍需符合数据范围和 `sessionAdmin` 策略，不能读取其他平台超管的会话。主动退出操作检查 `logoutMode`（CURRENT、ALL、BOTH）。
- 界面词条在 `/api/v1/languages/{code}/draft` 增量维护，通过 `/publish` 发布，客户端按 `/bundle` 获取已发布版本。企业可选语种在 `/api/v1/languages/tenant` 维护，空集合使用本租户启用语种。个人通过 `/api/v1/account/language` 保存偏好，登录后变更语言仍通过退出重登生效。
- 当前租户通过参数配置页面维护自己的参数，不提供删除覆盖以恢复平台值的操作。到期提醒通过 /api/v1/expiry-reminders 调整提前天数与渠道。
- `GET /api/v1/expiry-reminders/deliveries` 按当前接收域过滤，`GET /api/v1/tenants/{id}/expiry-deliveries` 按到期企业过滤。`ExpiryDelivery.tenantName` 是到期企业的当前名称。`ExpiryReminders.Deliveries` 先过滤分页，再按当页 `tenantId` 批量查名。该字段只读、不入库，企业已删除时可为空。
- 系统邮件和验证码时限读取当前租户参数，锁定提醒使用通知规则，发布方式、正文格式、回执方式由企业配置新建初值，单条公告仍可指定。报表执行预算和打印布局安全边界沿用现行实现。

### 公告与文件生命周期

- 主库和企业库通过 `20261216_015` 初始化阅读记录及文件归属、可见范围、回收与预览字段。使用已有版本化迁移和授权补种。未读取历史 Java 数据。
- `GET /api/v1/notices/draft-defaults` 返回生效策略，配置来源为 notice.publish_mode、notice.content_format、notice.receipt_mode。正文格式参数、草稿配置与公告记录统一使用 `PLAIN`（纯文本）或 `HTML`（富文本）。正文和译文支持最多 100 万个 Unicode 码点，HTML 清洗后也受此限制。附件按 attachmentFileIds 顺序显示，调整顺序需要重新审批。
- 个人公告统一从站内消息进入。回执待办分组指向 /messages?category=NOTICE，单条回执打开收件人详情。用户可标记已读，不能删除站内消息。
- 公告受众可使用 `/notices/mine/{id}`，管理详情使用 `/notices/{id}/manage`。管理访问不记录本人已读。业务回执和实际阅读分别统计。草稿预览不写入草稿和回执，发布预演按当前有效受众计算，发布时重新计算。
- `GET /api/v1/files/limits` 提供单文件限制。file.blocked_extensions 优先于 file.allowed_extensions。Files:PreviewMediaTypes 控制可用格式，空串禁用。预览使用实际内容类型、禁嗅探和沙箱响应，文本只按 UTF-8 纯文本处理。
- 文件默认 SCOPE，可设为 ORG 或 PRIVATE，均在原权限范围内收窄。转交校验来源及目标，保留创建者。普通删除保留原对象和归属，保留期由删除时的 file.recycle_days 决定。回收站过期后禁止恢复。独立任务 file_purge 按 Files:CleanupIntervalMs 轮询并清除到期对象，与日志归档开关分离。批量操作一次最多 100 项。头像仍使用个人资料的独立对象清理逻辑。
- 新按钮 file.upload、file.download、file.delete、file.restore、file.purge、file.transfer 在现有文件页面下授权，兼容 file.manage。原套餐的授权快照不会自动扩大，需同步时按管理流程重新套用。用户无文件中心权限时仍可通过公告专属路径查看被授权的附件。

### 高德行政区划同步

新系统和新租户的 `sys_region` 起始为空。开户不复制平台已同步的区划，重启也不会清理已有数据。首次使用前在当前租户执行全国或指定省份同步。空表时列表和级联查询返回空数组，指定省份可直接传省码，无需先做全国同步。

在系统参数的 `region` 分组维护 `region.amap_key`（高德地图 Web 服务 Key）。平台和企业各自保存加密值，留空编辑保留已存密钥。企业尚未配置时，后台使用平台当前密钥，不向企业返回平台密钥。新库及启用种子初始化的现有活动租户会补齐缺项。多实例需共享 Redis 与数据保护密钥环。

- 平台与企业均需 `settings.manage`。向 `POST /api/v1/regions/sync-amap` 发送 `{}` 默认同步全国至乡镇街道，发送 `{"maxLevel":3,"provinceCodes":["330000"]}` 仅同步浙江至区县。省码允许两位或六位，省略或空数组表示全国。
- HTTP 200 返回任务快照。轮询 `GET /api/v1/regions/sync-amap/status`，以 `SUCCEEDED` 或 `FAILED` 判断结果。同一租户重复发起返回 409。批次为一次全国请求及四级模式下所选各二级节点的请求，重试不重复计数。
- 层级按高德返回的 `level` 映射，`province` 为 1、`city` 为 2、`district` 为 3、`street` 为 4。父子关系允许跳级，例如东莞市下的万江街道为四级，父节点仍是东莞市。省直辖县若返回 `district` 则为三级。
- 拉取完成后按当前租户和编码批量写入，保留 ID、启停状态、备注和源中未返回的记录。街道按父编码与规范化名称生成稳定编码，若名称改变会产生新编码。已同步的错误层级随下次同步相应省份时更新，纠正街道需选择四级。区划仅提供查询与高德同步，不提供手工新增、编辑或删除。
- `Amap:BaseUrl` 默认指向高德 HTTPS 服务，HTTP 仅供本机回环模拟。每个任务的默认请求间隔为 250 毫秒（`Amap:IntervalMs`），单次超时 20 秒（`Amap:TimeoutSeconds`）。高德限流及瞬时网络异常最多退避重试三次。共用平台密钥的租户共享上游配额。

### 当前租户参数热更新

通过参数配置页面或 PUT /api/v1/parameters/{id} 修改本租户参数。缓存按租户和参数修订号区分。已发出的验证码和邮件链接保留原有效期。

| 业务 | 当前租户参数与生效时机 |
| --- | --- |
| 登录页 | `branding.allow_tenant_select` 未命中域名时控制租户选择。验证码开关和模式由品牌接口下发，切到 TURNSTILE 前先保存 `captcha.site_key`、`captcha.secret` 并核对 `captcha.verify_url`。窗口和频率用 `captcha.issue_window_seconds`、`captcha.issue_limit` |
| 文件和导入 | `file.preview_media_types` 为受支持类型的逗号列表，空值关闭预览。`file.probe_timeout_ms` 控制探活。`excel.import.max_upload_bytes`、`excel.import.max_rows` 同时用于限额展示和预检，HTTP 接收仍受 Multipart 限制 |
| 业务上限 | `pagination.max_size` 控制普通列表，`localization.max_interface_text_length` 限制译文编辑。报表和打印按本租户预算与业务限额取较小值 |
| 后台任务 | `notice.batch_size` 控制预约公告批次。`log_archive.batch_size`、`log_archive.max_run_seconds` 控制归档执行。保存 `log_archive.zone` 会重新计算 Cron 任务的触发时间。每日归档时刻通过 `PUT /api/v1/audit/archive-settings` 的 `runAt` 调整，默认 00:00 |

`captcha.secret` 与 `mail.password` 用数据保护密钥环按用途加密，编辑留空或传掩码保留原密文。列表、详情和导出均不提供明文。修改参数需要 `settings.manage`。

### 参数的初值与运行值

ParameterSeed.cs 提供平台首次初始化所需的内置参数。开户复制后，运行时读取当前租户记录。仅未配置的高德密钥会继承平台当前值。后台自定义参数只有在有调用方读取时才影响业务。

下表列出六个常用参数与对应的 ParameterSeed 初值配置键。

| 参数 | 可选覆盖键 | 谁可调整 | 实际用途 |
| --- | --- | --- | --- |
| `site.title` | `SiteTitle` | 平台、租户 | 登录页和工作区在无品牌标题时使用 |
| `pagination.defaultSize` | `DefaultPageSize` | 平台、租户 | 普通列表未传条数时使用，参数范围 1 至 100，生效值不超过 `pagination.max_size` |
| `file.maxUploadMB` | `MaxUploadMB` | 平台、租户 | 单文件上限 1 至 100 MiB，另受宿主上传限制，导入另有 `excel.import.*` 限制 |
| `login.maxAttempts` | `LoginMaxAttempts` | 平台、租户 | 登录失败锁定阈值，1 至 100 次 |
| `login.lockMinutes` | `LoginLockMinutes` | 平台、租户 | 触发锁定时采用的时长，1 至 1440 分钟 |
| `password.minLength` | `PasswordMinLength` | 平台、租户 | 初始、创建、导入、重置和修改密码时校验，范围 8 至 128，不重新验证存量密码长度 |

登录和切换租户返回的 `data.user`、`GET /api/v1/auth/me` 的 `data` 都提供 `siteTitle`、`defaultPageSize`、`maxPageSize`，无需参数管理权限。界面优先用非空的 `tenant.title`，其次用 `siteTitle`。匿名品牌接口按域名或租户编码匹配，未匹配使用平台，只有标题为空才回退。租户详情仍返回原值。普通列表显式条数超限会报错，报表查询、导出使用独立的 `report.*` 限制。

归档策略由 `ScheduledTaskSeed` 补种，默认语种由 `LanguageSeed` 提供。`NotificationSeed` 只补齐和复制通知模板，平台和企业各自保存投递规则。宿主配置控制数据库、Redis、目录、超时、缓存时长和调度种子频率，任务首次登记后以任务表为准。

- 阶段四 A 的文件存储使用 `Storage__Directory/files/<tenantId>/<basePath>`。配置中的 `basePath` 只接受安全相对目录。文件保留上传时的存储键，更换默认配置后仍按原键读取。LOCAL 探活在配置目录创建并自动删除探测文件。OSS、MINIO、S3 仅检查端点格式与 TCP 连通性，不验证云端鉴权，也不向远端传输文件。

## 管理端与签名接口写入

- 组织必须提交 `parentId`（根组织传 0）、`orgType`、`sortNo` 和 `status`。岗位填写排序与状态，角色另填 `dataScope`。账号需提交 `employeeStatus`、`employmentType` 和 `status`。性别可空，清空主岗后兼岗不会升为主岗。
- 开户必须提交 `tenantType`、`status`、`adminAccount`、`adminRealName` 以及有效套餐或非空 `grantedMenuIds`。独立库另填 `dbType`。根组织的类型与排序从平台参数 `org.root_type`、`org.root_sort_no` 取得。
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

数据集目录、授权、报表定义和打印快照按当前租户隔离。`Reports.Main` 指向 `db.Context`，共享库按租户过滤，独立库使用本企业库。`Reports.Available` 要求启用数据集，且内置按编码、自定义按来源类型核验来源权限。`organization` 与 `org_staff_summary` 需 `user.view`，`notices` 需 `notice.view`，`files` 需 `file.view`。`GET /api/v1/report-datasets/tenant-options` 只列出当前租户。未配置名单时仅跳过名单检查，显式保存时只接受当前租户标识或空名单。清空名单后数据集不可用。报表执行取 `report.view` 与来源权限的数据范围交集。

[ReportDatasetSeed](src/LuXiu.Application/Modules/Reporting/Services/ReportDatasetSeed.cs) 为 4 个内置数据集生成 `ColumnsJson` 时排除原始主键 `id`，保留可显示组织名称的 `orgId`。查询与打印仍可使用来源标识。平台补齐缺项，开户仅复制未配置授权的数据集并修正副本。启用补种后，平台及启用的共享库、独立库企业只修正仍与旧种子完整列文本一致的内置记录，不覆盖自定义列、列序或授权，既有企业不补建缺项。详见[列清单与升级条件](../wiki/modules/reporting-and-datasets.md)。

`GET /api/v1/report-datasets/source-options` 仅需 `datasets.manage`，返回 `ReportSourceOption[]`，每项含 `value`、`label`、`fields`。`fields` 按定义顺序返回 `{key,label,numeric}`，不暴露租户数据集和组织。`GET /api/v1/reports/options` 需 `report.view` 或 `report.manage`，`data.sources` 复用相同来源与字段，`data.orgs` 和 `data.datasets` 按权限过滤。内置组织人员汇总按实际来源返回 `sourceType=org_staff_summary`。来源字段、数据集字段和 `datasets[].filters[]` 由 `ReportFields.Describe` 统一命名，`orgId` 为「所属组织 / Organization」，`department` 为「组织名称（文本）/ Organization name (text)」。每个筛选项含 `key`、`label` 及可选的 `options`（`value`、`label`）。公告状态与文件状态分别来自只读字典 `notice_status`、`file_state`。`configJson` 支持 `groupBy`、`columns`、`filters`、`aggregates`、`metrics`、`sort`。请求和保存定义的分组字段只使用 `groupBy`，不读取旧字段 `dimensions`。查询与导出共享字段白名单，分页前统计汇总，超出源行数拒绝整次查询。`GET /api/v1/reports/limits` 与 `GET /api/v1/print-templates/limits` 返回当前生效的预算。企业可调低限制，平台系统参数决定资源上限。

`GET /api/v1/print-templates/bindings` 列出业务和报表字段。模板的 `binding.type` 取 `user`、`org`、`notice`、`file`、`report` 或 `oa`。报表须提供 `binding.reportId`，审批可指定 `definitionId`。样例预览沿用 `/preview`。发布后 `POST /api/v1/print-templates/{id}/render` 按 `recordId` 或报表 `query` 读取授权数据。`versionId` 可选，须属于当前模板。草稿不会改变已发布快照。`/retire` 退役后仅保留查看和样例预览，历史版本也不能发起真实打印。

`GET /api/v1/print-templates/{id}/record-options` 要求 `print.view` 和来源读取权限，按 `keyword` 分页搜索，返回 `Page<PrintRecordOption>`。`value` 是字符串主键，`label` 是可读名称。省略 `versionId` 时取草稿绑定，传入时使用本模板的发布快照。无绑定或报表绑定返回空页。 用户、组织、公告和文件依次要求 `user.view`、`dept.view`、`notice.view`、`file.view` 并执行各自的数据范围过滤。审批要求 `oa.instance.print` 和本人发起、任务或抄送的可读范围。详见[打印选择器与权限](../wiki/modules/reporting-and-datasets.md)。

平台在线用户列表按访问令牌有效期展示。Redis 模式在当前命名空间维护有序集合，刷新续期、切换租户与登出同步更新。升级前签发的会话仍可验证，重新登录或刷新后进入索引。手动结束会话同时吊销刷新资格。平台可启停公告预约扫描和到期统计，暂停时仍允许手动执行。审计支持按 `traceId` 联查，旧日志按已有动作和状态分类，原始耗时未知时保留空值。

代码生成器受 `Codegen__Enabled` 控制。开发默认开启，测试需显式启用，生产即使覆盖为 true 也拒绝读取元数据和预览。使用主库元数据校验表与列。`POST /api/v1/devtools/codegen/preview` 提供即时预览，导入配置后可按版本保存、同步物理列、预览与下载。配置保存在主库 `sys_gen_table`，删除配置不改物理表。CRUD、TREE、SUB 均从同一套预览文件写入 ZIP，生成器不向工作区写文件。树表与主子表写入模板采用长整型 id，按租户隔离列和软删除列生成过滤。接入项目时核对主键、控件、权限、路由、业务校验和外键类型，按需接线菜单及模块注册，避免将平台内置表直接作为通用写接口。

即时预览与已保存模板共用 `GeneratorPage.cs` 的 `VuePage`。页面采用 TDesign Vue Next、`tdesign-icons-vue-next` 离线图标和 Tailwind CSS v4 工具类。`CRUD` 使用 `t-table`，`TREE` 使用 `t-enhanced-table` 和 `t-tree-select`，`SUB` 追加可编辑明细表。提供分页参数时使用 `ListPagination`。

## 开放网关、实时通道与通知规则

`GET /api/v1/open-api/apps/{id}/keys` 返回 `keyLabel`。`GET /api/v1/open-api/calls/{id}/items` 返回 `resourceType` 与可空 `resourceName`。批次用户名称只在具备 `user.view` 且用户位于可见组织范围内时返回。

迁移 `20261216_005` 增加应用密文列，保留旧应用标识。仅有摘要的应用会返回 `requiresRotation=true`，由应用管理员轮换后才能签名。创建和轮换时仅一次返回密钥。生产部署需持久化并跨节点共享 Data Protection 密钥环。

开放目录由 `OpenCatalog` 管理。平台和企业应用分别通过 `GET /api/v1/open-api/endpoints` 读取可授权范围。现有 72 个签名端点，平台 11 个、企业 61 个。原 `orgs.read`、`users.read`、`notices.write` 首次补种启用，新增入口由平台在 `/api/v1/open-api/settings/{code}` 按需开启。应用按 `allowedScopes` 授权，可按目录标记在 `grants` 指定企业或部门子集。平台 `/api/v1/open-api/defaults` 管理默认额度、密钥有效期、幂等窗口和重试、批次限制。`OpenCatalog` 仅在缺少策略时写入内置值，兼容原 `OpenApi` 配置覆盖。

业务入口统一位于 `/api/v1/open/`。普通请求体最大 1 MiB，上传按 Multipart 和文件服务限制校验，代理需保留原始路径、查询串顺序和编码。使用 `X-App-Key`、`X-Timestamp`（Unix 秒，允许相差 300 秒）、`X-Nonce`（10 分钟内不可复用）和 `X-Signature`。签名原文由 HTTP 方法、带查询串的原始路径、时间戳、随机串和原始正文 SHA-256 小写十六进制摘要按顺序以 LF 连接，末尾无换行。签名值为 HMAC-SHA256 小写十六进制。按应用滚动统计最近 60 秒请求，调用记录支持按 `traceId` 联查。

密钥管理使用 `/api/v1/open-api/apps/{id}/keys`，可并行签发和独立吊销。未传 `X-Key-Id` 时使用当前主密钥。轮换可用 `graceMinutes` 保留旧密钥过渡期，期间需指定旧编号。写入、签发与上传须传 `Idempotency-Key`（8–128 位字母数字或 `._:-`），原公告草稿入口兼容省略。重试时保持请求路径、请求体及业务键不变，重新生成随机串和签名。成功复用返回 `Idempotency-Replayed: true`，一次性口令不重发。调用详情与尝试记录分别见 `/api/v1/open-api/calls/{id}` 和其下的 `attempts`，批次项见 `items`。日志不记录原始正文，主密钥和幂等结果使用 Data Protection 加密。

SignalR 地址为 `/hubs/realtime`。生产环境使用 HTTPS 和 WSS，网关日志需关闭查询串记录。连接时核对 JWT 和有效会话，按主体、会话和租户分组。客户端处理 `forceLogout`、`notificationChanged`、`pendingChanged`，重连时重新拉取未读数及待办。多节点使用同一 Redis 命名空间转发事件。

迁移 `20261216_006` 创建租户通知规则表并补充投递调度字段。未配置时不投递。`GET /api/v1/notification-rules` 返回 `NotificationRuleView[]`，未配置项仅业务类型与 `hasWebhookUrl=false` 有值，试投递返回 404。`PUT /api/v1/notification-rules/{businessType}` 要求五个开关、起止小时、时区、催办间隔和每日上限共 10 项。`webhookUrl` 省略或掩码保留原值，显式 null 或空白清除并须关闭回调。到期提醒仅实际入队后标记。静默时段暂缓，业务办结时关闭各渠道记录。默认每 2 秒按租户抢锁检查到期投递，每租户每批最多 20 条。未配置的外部渠道投递会返回 `ATTENTION`，不会回显底层异常。外部接收方应允许重复投递，外部发送和本地状态保存无法跨系统原子提交。

- `mail.mode` 默认 CAPTURE，只将 eml 保存到 `mail.capture_folder`，留空使用当前 `Storage.Directory` 下的 mail 子目录。生产发信前设置 `mail.host`、`mail.from`、`mail.port`、`mail.transport` 和按需提供的 `mail.username`、`mail.password`，再切换模式为 SMTP。默认 587、STARTTLS，支持 SMTPS。连接、读取、写入分别限时 5000 毫秒。每次发信重新核对配置。修改 `mail.delivery_interval_ms` 将同时更新投递任务的间隔及下一次执行时间，保留启停状态。之后若在调度页改用自定义 Cron，则以任务表为准。每轮读取 `mail.delivery_batch_size`。
- Webhook 地址按租户与业务类型加密。当前租户参数 `notification.allowed_webhook_origins` 用英文逗号分隔精确来源（含协议及非默认端口），留空禁止外发，不跟随重定向。生产环境仅配置受信任的 HTTPS 来源。

## 功能授权与运行维护

- 主库迁移 `20261216_007` 登记套餐、授权、变更历史、归档策略与存储作用域。`008` 在主库和独立库增加登录锁定与公告附件列。`009` 在主库建立 `sys_log_archive`。未配置授权的租户沿用全部可授功能，显式空授权仅保留公共菜单。套餐保存菜单快照，修改套餐后按企业重新套用才生效。套餐无人数限制或存储容量配额。
- 默认存储按租户独立维护，远端配置仅保存、加密和探活，实际文件仍保存在本地。公告附件由文件管理权限上传，已有文件按查看权限选择。受众经公告专属地址下载，不需要文件中心查看权限。
- `login.maxAttempts` 和 `login.lockMinutes` 默认 5 次、15 分钟。锁定时按已配置且启用的规则通知管理员。本人资料显示真实手机号，列表及登录信息使用掩码。本人头像限 PNG、JPEG、WebP，最大 2 MiB。
- `POST /api/v1/exports/{resource}` 支持 `users`、`roles`、`orgs`、`positions`、`tenants`、`tenant-packages`、`dict-items`、`parameters`、`audit-logs`。表头按请求语言显示，业务状态与枚举复用报表和打印的租户字典译文。字典存储值、技术编码、HTTP 响应码与链路 ID 保持原值。请求体使用列表筛选字段，导出忽略分页并限制 10000 行。报表、审计与管理导出默认 xlsx，可传 `format=csv`。文本单元格防止电子表格公式执行。
- 审计列表和详情默认遮蔽 IP。使用 audit.view 查询当前租户，单次查看来源地址和明文导出另需 audit.ip，操作本身留痕。
- `log_archive` 初始每日上海时间 00:00 执行。由 `ScheduledTaskSeed` 初始化审计、运行、开放调用、任务四类保留天数与开关。线上设置保存在归档策略和任务表。主库日志分批事务归档，独立租户开放调用先按原标识写入主库再移出来源库，重跑跳过已归档标识。备份时包含归档表。查询可选 `source=LIVE|ARCHIVE|ALL`。
- 八项任务中，`log_replay` 和 `notice_presence` 分实例领取，其他任务全局互斥。状态 1 自动运行，2 暂停但允许手动运行，3 禁用。仅日志补写允许原节点失败记录单次重试。任务支持六段数字 Cron 或 1000 至 86400000 毫秒间隔，按 `log_archive.zone` 计算。错过时 `IGNORE` 或 `SKIP` 跳过，`DEFAULT` 或 `FIRE_ONCE` 最多补执行一次。开放应用采用 HMAC，`api_key_revocation` 负责停用已过期的应用。
- `GET /health/live` 用于存活探测，`GET /health/ready` 检查主库和缓存，依赖不可用时返回 503，沿用健康结果缓存窗口。`GET /health` 保持原响应。平台运维可查在线接口说明及缓存组，按白名单组清理。缓存数包含当前节点的业务条目及命名空间内的 Redis 条目，字典和译文通过共享代次失效。会话组只读。

## 验收

默认只验收改动涉及的模块与关联链路。先跑完对应的前后端测试模块，再启动或复用真实前后端服务，在 Chrome 可见临时标签页联调主流程、次级弹窗与表格，核对选项的网络请求来源、桌面和 390×844 手机视口。范围内全部红线必查。仅负责人明确要求“全量”时才执行全量测试或全量实机联调。结束或中止时关闭并复核临时页，停止额外启动的临时服务并确认端口释放。

默认不操作桌面鼠标、键盘或抢占焦点，不动用户原有浏览器标签页。本机 Visual Studio 已打开且后端代码改动需要重启运行中的后端（如 `5180`）时，已获授权直接通过该窗口重启后端调试会话，随后立即释放窗口控制并清理辅助进程。

[EmptyDatabaseBootstrapTests.cs](tests/LuXiu.Tests/EmptyDatabaseBootstrapTests.cs) 使用隔离的 Testing 宿主，从零表主库启动并创建共享库和独立库企业。空库用例核对物理库初始状态、迁移账本、登录与种子内容。存量用例模拟旧数据集升级。两者均验证再次初始化无写入且字典缓存版本不变。按方法名运行这两项用例，见[定向验收命令](../wiki/foundation/dev-and-ops.md)。

本地真实集成验收设置 `LUXIU_TEST_MYSQL=1`、`LUXIU_TEST_MYSQL_USER`、`LUXIU_TEST_MYSQL_PASSWORD`、`LUXIU_TEST_REDIS_PORT=6379`，从环境提供仅供测试使用的数据库账号。测试会在回环 3306 新建随机 `luxiu_test_<32位随机GUID>` 主库及独立租户库，并使用 `luxiu:isolated:<随机GUID>` 命名空间。启动前校验实际目标，自动化集成测试不会使用固定的 `luxiu_test`。常规业务用例显式关闭验证码，登录专项单独验证环境默认值和开关行为。正常结束时仅清理本轮创建的库和命名空间。SignalR 用两个应用宿主验证跨节点转发，外部邮件和回调使用可控适配器。波次三验收必须同时配置真实 MySQL 和 Redis。

运行 `dotnet test LuXiu.sln --artifacts-path <临时构建目录>`。将 `LUXIU_OPENAPI_OUTPUT` 设为已有临时目录下的 JSON 完整路径可导出 OpenAPI，真实服务模式下同目录的 `environment-1.json` 与 `environment-2.json` 分别记录共享库和独立库验收环境。

## API 错误与语言

请求可设置 `Accept-Language`。服务端按权重从启用语种中匹配，优先完整语种代码，其次同一主语言。无匹配时优先选择 `zh-CN`，中文未启用时选择第一个启用语种。响应通过 `Content-Language` 标识语言。

菜单和字典运行态按 `SysMenu/title`、`SysDictType/name`、`SysDictData/label` 查询译文，详情保留原始值。不同租户的同名词条独立保存。译文按请求批量获取，节点本地缓存以共享版本号失效。批量写入空白译文会移除对应翻译。

`GET /api/v1/lang-texts/error-options` 需 `languages.manage`。`LanguageTextsController.ErrorOptions` 将 `ErrorCatalog.All` 的 244 项按错误码（`StringComparer.Ordinal`）排序，返回 `TranslationErrorOption[]`，`value` 为错误码，`label` 为请求语言对应的英文或中文内置提示。

`GET /api/v1/oa/definitions/dictionary-options` 需 `oa.definition.manage`。`OaDefinitions.DictionaryOptions` 仅列当前租户启用的字典类型，按 `orderNo`、`code` 排序并翻译名称。返回 `OaDictionaryOption[]`，`value` 为类型编码，`label` 为本地化名称。该接口供流程设计器选择字典，不要求额外的字典管理权限。

客户端按稳定的 `code` 分支，显示 `message`，使用 `traceId` 联查。模板参数放在 `details` 中，例如 `FIELD_TOO_LONG` 携带 `field` 和 `max`。模型校验的 `MODEL_VALIDATION_FAILED` 携带 `details.fields` 字段名数组，租户到期错误携带字符串 `details.tenantId`。不回传绑定器原始消息或用户提交的值。

新增错误时在 Core 下的 `ErrorCodes.cs` 和 `ErrorCatalog.cs` 登记常量、HTTP 状态和两种语言的同名占位符，通过 `Fault` 传递公开参数。Web 层通过 DI 解析 `IErrorMessageLocalizer`，优先使用 `SysErrorCode`、实体 ID `0` 和对应大写错误码的译文，查无记录或服务不可用时回退内置双语目录。运行测试前将 `LUXIU_ERROR_CATALOG_OUTPUT` 指向已有目录下的文件，可导出以 `error.<CODE>` 为键的 JSON 目录供前端同步。

### 认证集成与本人绑定

在系统配置的「认证集成」维护本租户登录方式。平台与企业查看均需 `settings.view` 或 `settings.manage`，写入及探活需要 `settings.manage`。创建返回 201，编辑在请求体传 `version`，删除在查询串传 `version`。有关联身份时先解绑，再删除或更换身份源。密钥单独通过 `secret` 写入，读取只得到掩码，更新传空值或 `******` 保留原密钥。更改密钥接收端需要重新提交密钥。

`configJson` 是 JSON 对象序列化后的字符串，禁止写入密钥。LDAP 配置 `host/port/useSsl/baseDn/bindDn/userFilter/accountAttr/nameAttr/emailAttr`。部署方通过 `Authentication__AllowedLdapServers` 明确允许的目录地址，格式如 `directory.example.org:636`，多个地址用英文逗号分隔，未指定时拒绝连接。使用 LDAPS 或 StartTLS，主机需信任目录证书。搜索过滤器如 `(uid={account})`，AD 可用 `(sAMAccountName={account})` 并对应设置账号属性。需能读取稳定的 entryUUID 或 objectGUID。留空 bindDn 表示匿名搜索。

OAuth 配置 `authorizeUrl/tokenUrl/userInfoUrl/redirectUri`，均使用不带查询串或片段的 HTTPS 域名地址。授权范围用 `scope`，企业微信提供 `corpId/agentId`，其他类型提供 `clientId`。通用 OIDC 使用授权码、PKCE S256 与 UserInfo 获取身份，未使用 ID Token 作为登录凭证。企业微信使用企业应用扫码登录、gettoken 和获取访问用户身份接口，钉钉使用个人用户令牌和本人通讯录接口，飞书使用 v2 令牌和用户信息接口。第三方探活只做参数及密钥完整性检查。

登录页调用 `GET /api/v1/auth/providers?tenantCode=...`。前端在发起授权的浏览器会话中暂存 state 与 providerId，回调先核对 state 再向后端提交 code 和 state。state 有效期 5 分钟，单次使用。绑定时 authorize 传 `bind=true`，发起和回调均携带原会话 Bearer，返回 `bound=true` 时保留当前会话。登录回调返回 `bound=false` 时使用新令牌。账号由管理员预先创建，只有已绑定身份才能通过外部认证登录。未绑定时返回 HTTP 403 和 `EXTERNAL_IDENTITY_UNBOUND`，同名账号也不会自动关联。

LDAP 用户先登录本地账号，再向 `POST /api/v1/account/bindings/ldap` 提交 `providerId`、目录 `account` 和 `password`，可附当前 `tenantCode`。验证成功返回 201，后续通过 `/api/v1/auth/ldap` 登录。本人在 `/api/v1/account/bindings` 查询绑定或按标识解绑。

OAuth 依次读取 `name`、`nick`，LDAP 读取 `nameAttr`。去除首尾空白后，空值和与外部标识相同的候选姓名均无效。没有可用姓名时，绑定和查询返回的 `externalName` 均为空字符串，账户绑定页显示 `—`。

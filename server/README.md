# LuXiu 后端工程手册

[项目总览](../README.md) · [配置与生效条件](配置迁移对照.md) · [接口契约](../wiki/foundation/api-and-errors.md) · [部署与恢复](../ops/部署与恢复.md)

服务以 .NET 10、ASP.NET Core 和 SqlSugar 为基础。一个宿主同时装配管理接口、签名开放接口、SignalR、后台作业、事务消息和 OA 工作流。本文面向开发、联调和发布人员。第一次在隔离环境启动可直接使用[零表示例](../README.md#本地快速上手)。

## 工程依赖

```mermaid
flowchart LR
  TEST["LuXiu.Tests<br/>测试宿主与契约校验"] -.-> HOST
  HOST["LuXiu.Web.Entry<br/>进程入口和 HTTP 管线"] --> APP["LuXiu.Application<br/>协作、报表、OA"]
  APP --> CORE["LuXiu.Core<br/>七个基础业务域与基础设施"]
```

| 工程 | 实现与职责 |
| --- | --- |
| [LuXiu.Web.Entry](src/LuXiu.Web.Entry/LuXiu.Web.Entry.csproj) | 22 个 C# 文件。[Program.cs](src/LuXiu.Web.Entry/Program.cs) 负责装配、租约和启动顺序，注册鉴权、审计、异常处理、Swagger、健康检查及实时通信 |
| [LuXiu.Application](src/LuXiu.Application/LuXiu.Application.csproj) | 116 个 C# 文件。`Collaboration`、`Reporting`、`Oa`，通过 [BusinessModules](src/LuXiu.Application/Infrastructure/BusinessModules.cs) 注册业务服务、事件订阅、工作流及种子 |
| [LuXiu.Core](src/LuXiu.Core/LuXiu.Core.csproj) | 310 个 C# 文件。`Tenancy`、`Organization`、`Configuration`、`File`、`Operations`、`OpenApi`、`Devtools` 及数据访问、锁、缓存与事件支持 |
| [LuXiu.Tests](tests/LuXiu.Tests/LuXiu.Tests.csproj) | 67 个 C# 文件，含 OIDC 测试夹具。66 个文件声明 256 个 `Fact` 和 89 个 `Theory`，参数化后的实际用例数以测试报告为准 |

### 依赖版本

[Directory.Build.props](Directory.Build.props) 统一目标框架 `net10.0`、可空检查、隐式引用及部分包版本。下表列出四个工程直接引用的 46 个不同包，同名同版本合并展示。ASP.NET Core Rate Limiting、Health Checks、Data Protection 和 SignalR 服务端来自共享框架。Polly v8 通过 HTTP 弹性组件接入。

| 用途 | NuGet 包与解析后的声明版本 |
| --- | --- |
| 数据访问与分布式 ID | `SqlSugarCore` 5.1.4.222、`Yitter.IdGenerator` 1.0.15 |
| 认证、凭据和目录 | `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.16、`Microsoft.IdentityModel.Protocols.OpenIdConnect` 8.26.0、`System.DirectoryServices.Protocols` 11.0.1、`Microsoft.Bcl.Cryptography` 10.0.16、`zxcvbn-core` 7.0.92 |
| 离线挑战与图形验证码 | `Altcha` 1.2.0、`Lazy.Captcha.Core` 2.2.11 |
| 对象存储与工作簿 | `AWSSDK.S3` 4.1.100.3、`MiniExcel` 2.0.1 |
| 流程执行与活动管理 | `Elsa.Workflows.Core` 3.11.3、`Elsa.Workflows.Management` 3.11.3 |
| 任务调度 | `Quartz.Extensions.Hosting` 3.22.17 |
| 事务消息与共享传输 | `DotNetCore.CAP` 10.1.1、`DotNetCore.CAP.RedisStreams` 10.1.1、`Savorboard.CAP.InMemoryMessageQueue` 10.0.0 |
| CAP 关系库提供程序 | `DotNetCore.CAP.MySql` 10.1.1、`DotNetCore.CAP.Sqlite` 10.0.2、`DotNetCore.CAP.SqlServer` 10.1.1、`DotNetCore.CAP.PostgreSql` 10.1.1 |
| 共享连接、节点锁与限流 | `StackExchange.Redis` 3.6.0、`DistributedLock.Redis` 1.1.1、`RedisRateLimiting` 1.2.1 |
| 业务缓存、背板与序列化 | `ZiggyCreatures.FusionCache` 2.11.0、`ZiggyCreatures.FusionCache.Backplane.StackExchangeRedis` 2.11.0、`ZiggyCreatures.FusionCache.Serialization.SystemTextJson` 2.11.0 |
| 缓存接口和 Redis 适配 | `Microsoft.Extensions.Caching.Hybrid` 11.1.0、`Microsoft.Extensions.Caching.StackExchangeRedis` 10.0.16 |
| 外部 HTTP 与实时通信 | `Microsoft.Extensions.Http.Resilience` 11.1.0、`Microsoft.AspNetCore.SignalR.StackExchangeRedis` 10.0.16 |
| 代码模板、富文本和邮件 | `Scriban` 7.7.0、`AngleSharp` 1.11.3、`HtmlSanitizer` 11.0.103、`MailKit` 5.2.0 |
| 接口文档与序列化 | `Swashbuckle.AspNetCore` 11.0.1、`System.Text.Json` 11.0.1 |
| 结构化日志 | `Serilog.AspNetCore` 11.0.1、`Serilog.Sinks.Console` 6.1.2、`Serilog.Sinks.File` 8.0.0 |
| 客户端与离线归属地 | `UAParser` 3.1.47、`IP2Region.Net` 3.0.2 |
| 服务端测试 | `Microsoft.NET.Test.Sdk` 18.13.0、`Microsoft.AspNetCore.Mvc.Testing` 10.0.16、`xunit` 2.9.3、`xunit.runner.visualstudio` 4.0.2 |

## 模块边界与开发约定

十个领域的目录和前端入口见[业务矩阵](../README.md#十个业务域)。模块只建立有实际实现的子目录。以通知规则为例，控制器绑定请求并鉴权，服务加载生效配置，领域策略执行纯校验，服务再提交覆盖记录。

```mermaid
flowchart LR
  API["Api/ · 路由与鉴权"] --> S["Services/ · 用例与事务"]
  API -.-> DTO["Dto/ · 契约"]
  S --> D["Domain/ · 规则与状态机"]
  S --> E["Entity/ · 持久化模型"]
  S -.-> DTO
  D -.-> ENUM["Enum/ · 状态与选项"]
  E -.-> ENUM
```

| 目录 | 命名与职责 | 实际入口 |
| --- | --- | --- |
| `Api/` | `<资源>Controller.cs`。只注入、调用服务，不注入 `Database` 或直接执行业务规则 | [NotificationRulesController](src/LuXiu.Application/Modules/Collaboration/Api/NotificationRulesController.cs) |
| `Services/` | 主服务名与控制器资源对应，`*Service.cs`。种子、作业、处理器、接口分别为 `*Seed.cs`、`*Job.cs`、`*Handler.cs`、`I*.cs` | [NotificationRuleService](src/LuXiu.Application/Modules/Collaboration/Services/NotificationRuleService.cs) |
| `Domain/` | 新增规则采用 `*Rules.cs`、`*Policy.cs`、`*Flow.cs` 或 `*Plan.cs`。仅放纯规则和状态机，不访问数据库、文件或 HTTP 上下文 | [NotificationPolicy](src/LuXiu.Application/Modules/Collaboration/Domain/NotificationPolicy.cs) |
| `Dto/` | 按资源归集请求、响应与辅助类型，使用 `<资源>Dtos.cs`，保留面向接口使用者的中文 XML 注释 | [NotificationRuleDtos.cs](src/LuXiu.Application/Modules/Collaboration/Dto/NotificationRuleDtos.cs) |
| `Entity/` | 单数实体名，声明表、列、索引与租户归属 | [NotificationRule](src/LuXiu.Application/Modules/Collaboration/Entity/NotificationRule.cs) |
| `Enum/` | 单数 `*Enum.cs`，用字典元数据提供业务选项 | [公共枚举](src/LuXiu.Core/Enum/) |

生产代码共 448 个 C# 文件。`Api/` 下 63 份控制器文件合并为 49 个控制器类型，含 475 个动作方法。`Services/` 下 133 份文件包括 103 份应用服务、15 份接口、7 份作业、4 份事件处理器及 4 份种子。私有 Quartz 作业通过分部类保持访问边界。44 份 `*Dtos.cs` 归集 266 个类型。分层静态核验未发现控制器直调领域类型或注入数据库。

### 一个请求如何到达业务服务

[宿主入口](src/LuXiu.Web.Entry/Program.cs) 在初始化完成后启用异常处理、Swagger、路由、CORS、限流和签名网关，再进入认证与授权。管理端使用 Bearer 令牌，开放端点按应用签名和策略检查。`/hubs/realtime` 在认证到期时关闭连接。常规成功 JSON 响应提供 `data` 与 `traceId`，错误按稳定业务码分支，下载和预览使用对应的流契约。

OpenAPI 3.0.4 有 364 条路径、476 项操作。断开账号会话的同一个方法处理全部会话与指定终端两条 DELETE 路径。接口变化后按[契约核验](../ops/工程对照与验收.md)导出 JSON，再由[前端手册](../web/README.md)给出的命令生成并核对类型。

## 宿主、企业与数据生命周期

### 登录与隔离

`sys_tenant` 仅登记企业。宿主采用 `TenantId=0` 和 `AccountType=999`。绑定域名锁定企业，统一入口留空访问宿主。`POST /api/v1/auth/change-tenant` 传企业 ID 进入代管，传 `{"tenantId":"0"}` 返回。代管保留超管权限，`originTenantId` 与当前域分开，审计保留原操作人与目标企业。

- 共享企业使用主库。每个 [Store](src/LuXiu.Core/SqlSugar/Store.cs) 绑定租户与软删除过滤器。独立企业按加密连接路由到专库，仍使用租户过滤。
- 主库全局菜单按 `superAdminOnly` 区分超管专属节点。普通企业账号的可用菜单受角色与企业功能授权共同约束。多语言标签、组织范围和数据权限在当前域解析。
- 开户创建企业、授权和本域根组织、管理员与本地存储，不复制配置目录。外部认证只允许已绑定账号登录，绑定关系按企业与认证源一一对应。

### 空库与重复启动

1. [SnowIdLease](src/LuXiu.Web.Entry/Infrastructure/SnowIdLease.cs) 在写业务数据前占用节点号。[Bootstrap](src/LuXiu.Core/Infrastructure/Bootstrap.cs) 获取 `schema:bootstrap` 锁后先准备主库，再执行主库种子，最后处理启用且有效的独立企业库。
2. [EntitySchemaPlan](src/LuXiu.Application/Infrastructure/EntitySchemaPlan.cs) 扫描两个产品程序集中的非抽象 `[SugarTable]` 实体。主库 70 表、79 个声明索引，独立库仅同步实现 `ITenantIdFilter` 的 61 表、70 个声明索引。CAP 自身收发与可选锁表另计。
3. [EntitySchemaSync.InitTable](src/LuXiu.Core/SqlSugar/EntitySchemaSync.cs) 比对表与列，按名称补缺索引，处理 MySQL 物理列注释。保留未映射列，结构相同时无 DDL。预检发现差异时按 `MIGRATION_CONFLICT` 的 `table`、`kind`、`name` 定位。
4. `Bootstrap.InitSeedData` 在主库事务中执行 11 个种子模块。先按 `SeedOrder`、再按完整类型名排序。三个单表种子通过 [ISqlSugarEntitySeedData<T>](src/LuXiu.Core/SeedData/ISqlSugarEntitySeedData.cs) 接入同一流程，以稳定业务键生成确定性主键，补齐缺项。初始仅创建一个宿主超管，企业列表和行政区划为空。

### 基线、覆盖与恢复

十类配置包括字典、参数、语言和译文、区划、通知规则、通知模板、报表数据集、开放策略、归档策略与定时任务。[Store.Effective](src/LuXiu.Core/SqlSugar/Baseline.cs) 按业务键合并允许继承的记录，覆盖保持对外标识稳定。`Store.SaveSetting` 首次保存差异时创建企业行，`Store.Reset` 校验归属与版本后移除该覆盖。区划、语言包和关联任务另有整套或联动规则。

[通知规则种子](src/LuXiu.Application/Modules/Collaboration/Services/NotificationSeed.cs) 提供五条规则，[模板种子](src/LuXiu.Application/Modules/Collaboration/Services/NotificationTemplateSeed.cs) 提供 20 份模板。企业继承时移除宿主 Webhook 密文和启用标志。12 项 POST 恢复操作均无请求体，业务译文另有 DELETE。见[恢复接口](../wiki/foundation/api-and-errors.md)与[全局种子说明](../wiki/foundation/backend-and-data.md)。

## 基础设施运行机制

### 缓存与节点协调

[IDictionaryRevision.Stamp](src/LuXiu.Core/Infrastructure/DictionaryRevision.cs) 合并 `(globalRev, tenantRev)`。事务内对同一域去重，提交后失效。宿主改动推进全局修订号，企业改动只推进本企业修订号。宿主的第二段固定为 0。

- [BusinessCache](src/LuXiu.Core/Infrastructure/BusinessCache.cs) 通过 FusionCache 读写字典、参数和译文。共享部署使用 Redis 二级缓存与背板。导入预览和区划同步进度在启用共享层时跳过本地层，防止另一节点读到陈旧进度。
- HybridCache 合并本节点的健康探测和 OIDC 公开文档读取。`GET /health/live` 仅检查进程，`GET /health/ready` 检查主库与缓存，依赖异常返回 503。`GET /health` 返回综合结果。健康信息不从其他节点复用。
- [RedisDistributedLock](src/LuXiu.Core/Locking/RedisDistributedLock.cs) 基于 DistributedLock.Redis。发号节点键为 `{Redis:Namespace}:{SnowId:WorkerPrefix}:worker:{WorkerId}`，租期 60 秒，每 20 秒尝试续租。正常停止释放租约，发号节点失去所有权时请求停机。应用和 SqlSugar 共用 Yitter 发号器。集群共享前缀与位宽，每个活动节点的 `SnowId:WorkerId` 必须不同。

### Quartz.NET 调度与 CAP 事务事件

[TaskActionService](src/LuXiu.Core/Modules/Operations/Services/TaskActionService.cs) 注册 Quartz 托管调度器。数据库保存计划、企业进度和执行日志，Quartz 持有可重建的内存触发器。[TaskRegistryService](src/LuXiu.Core/Modules/Operations/Services/TaskRegistryService.cs) 在启动、计划提交、企业状态变化和 Redis 重连时对齐触发器。以工作域和任务代码区分作业，执行前复查版本、有效工作域与租约。手动执行和区划同步使用即时作业。

[TaskSchedule](src/LuXiu.Core/Modules/Operations/Domain/TaskSchedule.cs) 处理毫秒间隔和按配置时区执行的六段 Cron。对外秒字段在首位，周日可写 0 或 7。错过触发点时，`DEFAULT` 使用 Quartz 智能策略，`FIRE_ONCE` 立即补一次，`SKIP` 和 `IGNORE` 跳至下一次。归档计划与归档策略联动。

[EventPublisher](src/LuXiu.Core/EventBus/EventPublisher.cs) 把 CAP 发布记录与业务操作写在同一物理库、同一事务中，提交后再交给传输层。共享部署使用 Redis Streams，开发和测试的单进程模式使用内存传输，两者都保留关系库中的消息记录。

[CapDatabases](src/LuXiu.Core/EventBus/CapDatabases.cs) 选择对应库的存储实现，Oracle 使用项目适配层。CAP 存储初始化遵守结构写入开关和启动锁。[DomainSubscriber](src/LuXiu.Core/EventBus/DomainSubscriber.cs) 校验工作域，在业务订阅事务中以消息标识写入 `sys_event_receipt` 去重。外部调用有各自的投递记录和幂等边界，接收端也需按业务事件标识去重。积压、恢复与 Redis 流保留见[部署手册](../ops/部署与恢复.md)。

### 工作流与对象存储

[OaWorkflowService](src/LuXiu.Application/Modules/Oa/Services/OaWorkflowService.cs) 在进程内运行 Elsa Workflows 3。[OaRuntimeService](src/LuXiu.Application/Modules/Oa/Services/OaRuntimeService.cs) 将发布版流程映射到 `Sequence`、`Switch`、`Fork` 和审批活动。预览与办理共用流程图。待办或同步子流程挂起时，工作流状态、书签和参与事实进入 `oa_process_instance.state_json`。后续命令按原发布版本匹配书签及审批单版本，事务回滚时不能推进其他分支。回调经 CAP 投递，无需单独部署 Elsa 服务。

[FileService](src/LuXiu.Core/Modules/File/Services/FileService.cs) 记录上传时的配置和对象键。`LOCAL` 使用私有文件卷，`MINIO`、`S3`、`OSS` 和 `TENCENT_COS` 使用 [S3ObjectService](src/LuXiu.Core/Modules/File/Services/S3ObjectService.cs) 经 AWSSDK.S3 接入兼容端点。配置桶、区域、凭据与 `pathStyle`，连接探测使用带签名的 `HeadBucket`。切换默认配置只影响新文件。下载按流返回，云对象在要求回读时复验长度与摘要。移入回收站保留对象。永久删除时，本地文件先改名并在提交后清除，云端对象由同事务发布的 CAP 消息触发清理。

### 认证、限流和外部 HTTP

1. [Captchas](src/LuXiu.Core/Infrastructure/Captcha.cs) 默认使用算术图形，另支持动态图形、ALTCHA 与 Turnstile。ALTCHA 模式从 `GET /api/v1/auth/captcha` 取得 `challenge`，提交 `captchaId` 和完整 Base64 `payload` 到 `POST /api/v1/auth/captcha/verify`。使用返回的 `captchaId` 与 `captchaCode` 登录。挑战和通行码均为单次使用，三个请求的企业上下文须一致。
2. [OidcService](src/LuXiu.Core/Modules/Tenancy/Services/OidcService.cs) 使用 OpenID Connect 授权码、PKCE 和 nonce。配置 `issuer`、`clientId`、`redirectUri` 及包含 `openid` 的 `scope`。使用发现文档，或在内网显式提供公钥 `jwks` 与授权、令牌端点。检查签名、签发方、受众、有效期与主体。公钥轮换时只重新获取一次公开元数据，不重复兑换授权码。私网 HTTPS 来源由宿主在 `Oidc:TrustedOrigins` 中列明，密钥经独立秘密字段设置。
3. [RequestLimits](src/LuXiu.Core/Infrastructure/RequestLimits.cs) 使用分区限流器。验证码、找回密码与外部认证采用固定窗口，签名应用和端点采用 60 秒滑动窗口。共享部署使用 RedisRateLimiting。拒绝时返回 429、`Retry-After` 与限流响应头。
4. 命名 HTTP 客户端通过 Polly v8 处理超时与熔断，令牌交换、外部验证码和回调等 POST 禁用传输层自动重放。OA 通过延迟消息管理业务重试，每次重签，同一事件使用 `X-LuXiu-Event-Id`。

### 代码生成

[DevtoolsService](src/LuXiu.Core/Modules/Devtools/Services/DevtoolsService.cs) 从程序集加载六个 [Scriban 模板](src/LuXiu.Core/Modules/Devtools/Templates/)，启用严格变量检查。即时预览与生成包使用同一渲染逻辑，Vue 页面放在目标业务域的 `pages/` 下。生产环境不开放代码生成器。接入前须审核范围过滤、字段、权限、模块注册、菜单及[生成页面的相对导入](../wiki/modules/devtools.md)。

## 启动与配置

内容根下的 `appsettings.json` 提供公共值，`appsettings.{Environment}.json`、环境变量和命令行按顺序覆盖。环境变量使用双下划线，例如 `Database__Initialization__AutoUpgrade`。三份本机环境文件不纳入版本控制，不复制到输出或发布目录。显式 URL、主机端口或调试配置优先于下表。

| 环境 | 后端入口 | 前端联调 | 目标与要求 |
| --- | --- | --- | --- |
| Development | `127.0.0.1:5180` | `5173` | 显式选择开发库和缓存，允许单机模式 |
| Testing | `127.0.0.1:8180` | `5174` | 独立的测试库、Redis 命名空间、数据根和日志作用域 |
| Production | `127.0.0.1:9180` | 正式站点反向代理 | 使用共享 Redis 和稳定的 JWT 秘密，常规启动关闭自动写入 |

[HostConfiguration](src/LuXiu.Web.Entry/Infrastructure/HostConfiguration.cs) 拒绝开发或测试环境误用隐式主库和共享缓存目标。`DataSource:DbType` 取 0 MySQL、1 SQL Server、2 SQLite、3 Oracle、4 PostgreSQL。`ConnectionStrings:Main` 非空时优先于分项配置。生产 `Jwt:Secret` 至少 32 字符。`Storage:Directory` 下的 `keys` 必须和数据库成对备份。首次宿主资料、数据路径及环境差异详见[配置对照](配置迁移对照.md)。

| `Database:Initialization` | 生效条件 |
| --- | --- |
| `AutoUpgrade` | 常规初始化写入的总开关，公共值为关 |
| `PreviewOnly` | 开启后检查结构并退出，不写入表和种子。空库会报告缺表 |
| `CreateDatabase` | 允许写入时，按权限创建缺失的 MySQL 主库。SQLite 文件规则另见配置说明 |
| `InitializeTables` | 允许写入时，同步实体结构并检查 CAP 存储 |
| `InitializeSeedData` | 允许写入时，在主库补齐全局种子 |
| `ExitAfterInitialization` | 完成初始化后退出，不启动 HTTP 或后台服务，单独开启不授予写权限 |

常规启动写入要求 `AutoUpgrade=true` 且 `PreviewOnly=false`。独立企业开户走专门的目标库置备流程，预检模式下禁止置备。生产首次初始化或维护完成后撤下写开关，再以常规服务启动。

## 开发、定向验证与发布

以下 PowerShell 从 `server/` 运行。构建和报告目录需可写且与业务数据分离。开发运行示例以已核准的本机 Development 配置为前提。没有环境文件时使用[根目录的空库示例](../README.md#本地快速上手)。

### 构建与调试

```powershell
$tag = Get-Date -Format 'yyyyMMdd-HHmmss'
$build = Join-Path 'Z:\Codex\Builds\LuXiu' "server-$tag"
$results = Join-Path 'Z:\Codex\Tests\LuXiu' "server-$tag"
$env:TEMP = $env:TMP = $env:TMPDIR = 'Z:\Codex\Temp'
dotnet build .\LuXiu.sln --artifacts-path $build
if ($LASTEXITCODE -ne 0) { throw '构建失败' }
$env:DOTNET_ENVIRONMENT = $env:ASPNETCORE_ENVIRONMENT = 'Development'
$entry = Join-Path $build 'bin\LuXiu.Web.Entry\debug\LuXiu.Web.Entry.dll'
dotnet $entry --contentRoot (Resolve-Path .\src\LuXiu.Web.Entry).Path
```

Visual Studio 可打开 [LuXiu.sln](LuXiu.sln)，将 LuXiu.Web.Entry 设为启动项目。[Swagger UI](http://127.0.0.1:5180/swagger) 与 [JSON 契约](http://127.0.0.1:5180/swagger/v1/swagger.json) 使用实际监听端口。停止调试后可沿用同一终端的输出变量。

### 按方法执行测试并导出契约

```powershell
New-Item -ItemType Directory -Path $results -Force | Out-Null
$filter = @(
    'FullyQualifiedName~EmptyDatabaseBootstrapsOnceAndNewCompaniesUseGlobalBaselinesWithoutCopies'
    'FullyQualifiedName~SystemLoginAndBoundCompaniesKeepAccountsAndActingAuditSeparate'
    'FullyQualifiedName~LoginLogoutAndOpenApi'
) -join '|'
$previous = $env:LUXIU_OPENAPI_OUTPUT
try {
    $env:LUXIU_OPENAPI_OUTPUT = Join-Path $results 'OpenAPI-3.0.4.json'
    dotnet test .\tests\LuXiu.Tests\LuXiu.Tests.csproj --artifacts-path $build --results-directory $results --filter $filter
    if ($LASTEXITCODE -ne 0) { throw '定向测试失败' }
    if (!(Test-Path -LiteralPath $env:LUXIU_OPENAPI_OUTPUT)) { throw '缺少导出契约' }
} finally {
    $env:LUXIU_OPENAPI_OUTPUT = $previous
}
```

`LoginLogoutAndOpenApi` 在指定输出时写出契约。改动调度、消息、对象存储或工作流时，按[定向验收清单](../ops/工程对照与验收.md)选择关联测试及真实服务联调。测试文件常使用分部类型，筛选以实际方法名为准。

### 独立发布包

```powershell
$release = Join-Path 'Z:\Codex\Builds\LuXiu' ("publish-" + (Get-Date -Format yyyyMMdd-HHmmss))
dotnet publish .\src\LuXiu.Web.Entry\LuXiu.Web.Entry.csproj -c Release --artifacts-path "$release\artifacts" -o "$release\service"
if ($LASTEXITCODE -ne 0) { throw '发布失败' }
```

生产环境在目标服务目录提供配置与密钥，按[部署与恢复](../ops/部署与恢复.md)预检、维护并核查就绪探针。发布物不应包含开发凭据、业务文件或密钥环。

## 开发红线

- 领域规则保持纯计算，跨模块联动通过公开服务、Core 接口或事件。改动公共能力须核对全部调用方。
- 业务选项由字典或接口提供，表单和请求缺省遵守参数与显式默认项规则。保留数据库内置业务种子，新增基线须覆盖零表启动、两种企业、覆盖与恢复。
- 严格校验必填项、归属、权限、版本和有效范围。禁止在响应、日志、诊断消息中泄露秘密。
- 接口、实体或目录变化同步类型、三端词条和知识库。执行范围与提交要求以 [AGENTS.md](../AGENTS.md) 为准。

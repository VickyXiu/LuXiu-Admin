# LuXiu .NET 后端

本目录为 LuXiu 多租户后台管理系统的 .NET 10 后端工程，采用单向三工程分层（`LuXiu.Web.Entry → LuXiu.Application → LuXiu.Core`）+ xUnit 集成测试。首次启动面向专属零表主库，宿主标识为 `0`，`sys_tenant` 仅存真实企业租户。

---

## 技术栈

| 领域 | 选型与版本（见 `Directory.Build.props` 与各 `.csproj`） |
| --- | --- |
| 运行时与框架 | `.NET 10`（`net10.0`、`Nullable=enable`）、`ASP.NET Core Web API`、`System.Text.Json 11.0.1` |
| 数据访问与多库 | `SqlSugarCore 5.1.4.222`（支持 MySQL / SQL Server / SQLite / Oracle / PostgreSQL，反射自动建表与列/索引/注释同步） |
| Redis 与实时通信 | `StackExchange.Redis 3.6.0`、`Microsoft.AspNetCore.SignalR.StackExchangeRedis 10.0.16` |
| 分布式锁 | `DistributedLock.Redis 1.1.1`（`Medallion.Threading.Redis`，自动续租和失锁通知），进程内独占使用 `System.Threading.RateLimiting` |
| 业务缓存与节点失效 | `Microsoft.Extensions.Caching.Hybrid 11.1.0`、`Microsoft.Extensions.Caching.StackExchangeRedis 10.0.16`、`ZiggyCreatures.FusionCache 2.11.0`、`ZiggyCreatures.FusionCache.Backplane.StackExchangeRedis 2.11.0`、`ZiggyCreatures.FusionCache.Serialization.SystemTextJson 2.11.0` |
| 流量与健康检查 | `Microsoft.AspNetCore.App` 内置 `Microsoft.AspNetCore.RateLimiting`、`HealthChecks`、`IHttpClientFactory`，另用 `RedisRateLimiting 1.2.1`、`Microsoft.Extensions.Http.Resilience 11.1.0`（`Polly.Core 8.7.0`） |
| OIDC 认证源 | `Microsoft.IdentityModel.Protocols.OpenIdConnect 8.26.0`（发现文档、JWKS、ID 令牌校验） |
| 代码生成 | `Scriban 7.7.0`，模板随程序集嵌入，预览与 ZIP 下载共用同一渲染流程。Vue 页面路径为 `web/src/modules/{module}/pages/{entity}Page.vue` |
| 认证、安全与目录 | `Microsoft.AspNetCore.Authentication.JwtBearer 10.0.16`、`System.DirectoryServices.Protocols 11.0.1`（LDAP）、`Microsoft.Bcl.Cryptography 10.0.16`、`zxcvbn-core 7.0.92`、`HtmlSanitizer 11.0.103` |
| 验证码与客户端识别 | `Lazy.Captcha.Core 2.2.11`、`Altcha 1.2.0`（ALTCHA v2 离线人机校验，已移除 `Lazy.SlideCaptcha.Core 2.0.1`）、`UAParser 3.1.47`、`IP2Region.Net 3.0.2`（纯离线 IP 地区库） |
| 文档、日志与工具 | `Swashbuckle.AspNetCore 11.0.1`（OpenAPI 3.0.4）、`Serilog.AspNetCore 11.0.1`（Console/File）、`Yitter.IdGenerator 1.0.15`（雪花 ID）、`MiniExcel 2.0.1`、`MailKit 5.2.0`、`AngleSharp 1.11.3` |
| 调度与即时作业 | [Quartz.Extensions.Hosting 3.22.17](https://www.nuget.org/packages/Quartz.Extensions.Hosting/3.22.17)（Quartz 与 Quartz.Extensions.DependencyInjection 同版），移除 Cronos 0.13.0 |
| 对象存储 | [AWSSDK.S3 4.1.100.3](https://www.nuget.org/packages/AWSSDK.S3/4.1.100.3)（Apache-2.0），由 SDK 发送并签名。传递依赖为 `AWSSDK.Core 4.1.100.4`、`AWSSDK.Extensions.Numerics 4.1.100` |
| OA 流程执行 | [Elsa.Workflows.Core 3.11.3](https://www.nuget.org/packages/Elsa.Workflows.Core/3.11.3)、[Elsa.Workflows.Management 3.11.3](https://www.nuget.org/packages/Elsa.Workflows.Management/3.11.3)（MIT），负责执行、活动注册、书签和状态序列化。传递引入的 `Elsa.Api.Common`、`Elsa.Caching`、`Elsa.Common`、`Elsa.Expressions`、`Elsa.Features`、`Elsa.Mediator` 均为 3.11.3 |
| 事务消息与存储 | [DotNetCore.CAP 10.1.1](https://www.nuget.org/packages/DotNetCore.CAP/10.1.1)、DotNetCore.CAP.MySql 10.1.1、DotNetCore.CAP.SqlServer 10.1.1、DotNetCore.CAP.PostgreSql 10.1.1、[DotNetCore.CAP.Sqlite 10.0.2](https://www.nuget.org/packages/DotNetCore.CAP.Sqlite/10.0.2)，Oracle 沿用现有 SqlSugar 驱动接入 CAP 存储接口 |
| 消息传输 | [DotNetCore.CAP.RedisStreams 10.1.1](https://www.nuget.org/packages/DotNetCore.CAP.RedisStreams/10.1.1)、[Savorboard.CAP.InMemoryMessageQueue 10.0.0](https://www.nuget.org/packages/Savorboard.CAP.InMemoryMessageQueue/10.0.0) |
| 自动化测试 | `xUnit 2.9.3`、`Microsoft.AspNetCore.Mvc.Testing 10.0.16`、`Microsoft.NET.Test.Sdk 18.13.0` |

---

## 后端开发红线（摘要，完整版见 [AGENTS.md](../AGENTS.md)）

1. **严格单向分层**：跨工程 `Web.Entry → Application → Core`；模块内部 `Api/ → Services/ → Domain/ & Entity/`。`Api/` 只注入并调用 `Services/`，严禁注入 `Database` 或直调 `Domain/`；`Domain/` 仅放纯业务规则与状态机，严禁依赖数据库、IO 或 `HttpResponse`/`HttpContext`。
2. **跨模块边界**：跨模块联动只允许通过公开服务、Core 抽象接口或事件总线，严禁跨模块直接读写对方实体表。
3. **框架优先**：主流成熟开源框架优先 → 新型活跃开源框架次选 → 确无合适开源方案或无法兼得时再薄手写，严禁重复造基础轮子。
4. **自动升级与零拷贝**：严禁手写版本迁移步进列表或迁移账本表；所有改动必须满足全新零表空库直接启动并可用，严禁删减既有内置业务种子数据。
5. **契约与双语同步**：接口或模型变动必须同步中文 XML 注释并导出 OpenAPI 供前端重生成类型；错误码与界面文本保持三端双语 100% 一致。

---

## 工程与模块结构

### 工程分层

| 工程 | 职责与入口 |
| --- | --- |
| `src/LuXiu.Core` | 平台基础模块（`Tenancy`、`Organization`、`Configuration`、`File`、`Operations`、`OpenApi`、`Devtools`）、实体基类（`Entity/Base`）、SqlSugar 路由与结构同步、`EventBus`、`Locking`、本地化与基础种子 |
| `src/LuXiu.Application` | 企业业务模块（`Collaboration`、`Reporting`、`Oa`）、`Infrastructure/BusinessModules.cs` 与实体发现计划 |
| `src/LuXiu.Web.Entry` | `Program.cs` 宿主入口、认证/异常处理/OpenAPI/审计装配、`Hubs/RealtimeHub.cs`、多环境配置 |
| `tests/LuXiu.Tests` | 领域单测、HTTP 契约、隔离库结构同步与业务定向回归 |

### 模块内部目录与调用方向

```text
Modules/<模块>/
├── Api/       HTTP 控制器与路由（继承 Api，仅注入并调用 Services/，严禁直调 Domain/ 或注入 Database）
├── Domain/    纯业务规则与状态机（严禁依赖数据库、IO 或 HttpResponse/HttpContext，配独立单测）
├── Dto/       按业务资源归集请求与响应模型，文件名为 <资源>Dtos.cs，保留中文 XML 文档注释
├── Entity/    数据表实体（[SugarTable] + [SugarColumn]）
├── Enum/      模块专属枚举
└── Services/  应用服务、事件处理器与任务调度（唯一调用 Domain/ 与读写本模块 Entity/）
```

### 模块内命名

- 控制器沿用 `<资源>Controller.cs`。应用服务的文件名与类名一致，以业务资源命名，例如 `NoticesController` 调用 `NoticeService`，`PrintTemplatesController` 调用 `PrintTemplateService`。运维模块的主服务为 `OperationsService`。
- `Services/` 中的种子、调度任务和事件处理器分别使用 `*Seed.cs`、`*Job.cs`、`*Handler.cs`。跨模块接口单独存放在 `I*.cs` 中。Quartz 私有作业通过分部类保留原有的访问范围。
- `Dto/` 按资源归集输入、查询和返回模型。例如 `TenantDtos.cs` 包含开户、启停和续期模型，`NotificationRuleDtos.cs` 包含保存、试投递和规则视图。文件分组不改变公开类型名、路由或 JSON 字段。

---

## 多租户与自动同步机制

- **宿主与企业分离**：宿主超管 `SuperAdmin`（`AccountType = 999`，`TenantId = 0`）默认拥有全系统菜单与权限，支持切入企业代管并记录双主体审计；`sys_tenant` 仅存真实企业（共享库 `TenantType = 1` / 独立库 `TenantType = 2`），开户零拷贝元数据。
- **自动建表与种子同步**：启动持有分布式锁 `schema:bootstrap`，反射扫描非抽象 `[SugarTable]` 实体自动比对并同步物理表、列定义、索引及 MySQL 列注释（默认只增改、不自动删表/删列，二次启动零 DDL）；反射扫描种子模块按 `[SeedOrder]` 与确定性主键同步主库全局基线。
- **全局基线 + 租户增量覆盖**：主库维护全局单份内置基线（`TenantId = 0`），租户修改仅写增量覆盖行（`TenantId = T`）并支持一键恢复默认，配合 `(globalRev, tenantRev)` 双层缓存修订号自动失效。
- **发号器与节点租约**：应用与 SqlSugar 共用 `Yitter.IdGenerator`，启动抢占 `{Redis.Namespace}:{SnowId.WorkerPrefix}:worker:{WorkerId}`（60s 租约 / 20s 续期），多节点须配置不同 `SnowId:WorkerId`。

---

## 基础设施运行约定

- **租约**。正常停机立即释放节点号。进程异常退出后等待 Redis 键过期，最长约 60 秒。运行中收到 `HandleLostToken` 时发号节点请求停机，业务任务中止后续工作。仅单进程开发与测试可启用内存模式。
- **缓存**。字典、参数和译文使用 FusionCache 本机缓存及共享 Redis，键含全局与企业修订号，清理时由 Redis 背板通知其他节点。导入预览和区划同步状态只使用当前部署的权威存储层。HybridCache 在本机合并并发探针和 OIDC 公开文档读取。`/health` 显示可用性，`/health/live` 表示进程存活，依赖异常时 `/health/ready` 返回 503。
- **任务调度**。Quartz 随宿主启停，启动、租户状态切换、计划提交和 Redis 重连时根据生效配置重建或更新内存触发器。集群使用 Redis 通知其他节点。任务配置、租户进度与 `sys_scheduled_task_log` 执行历史仍由业务库保存。系统作业使用宿主域，业务巡检覆盖启用的共享库与独立库企业。每次执行重新校验计划、租户与租约，抢锁失败记作 `SKIPPED_LOCKED`。手动执行与区划同步使用即时作业。
- **时间表达式**。按配置时区运行六段 Cron（秒在首位，星期日为 0 或 7）或毫秒间隔。下一次执行时间和错过触发点的处理均由 [Quartz](https://www.quartz-scheduler.net/documentation/quartz-3.x/tutorial/crontriggers.html) 计算。`DEFAULT` 使用 Quartz 智能策略，`FIRE_ONCE` 立即补一次，`SKIP` 和 `IGNORE` 跳到下一次。夏令时前移导致本地时刻不存在时，按下一有效时刻执行。归档任务不再读取 `LogArchive:CheckIntervalMs`。
- **事务事件**。CAP 发布记录随业务写入同一物理库、同一事务。建表受 `schema:bootstrap` 和自动升级开关控制。启用 Redis 时使用独立命名空间下的 Streams 消费组，单机模式使用内存传输。两种传输都保留数据库收发记录、失败重试与过期清理。业务订阅与 `sys_event_receipt` 幂等凭据一起提交，后台回收超出消息保留期和恢复窗口的凭据。Redis 8.2 及以上使用 [XTRIM ACKED](https://redis.io/docs/latest/commands/xtrim/) 清理所有消费组均已确认的过期消息。更早的 Redis 版本需由运维按消费进度管理流容量。
- **文件存储**。默认 `LOCAL` 仍在 `Files:Root` 下按企业隔离。选用 `MINIO`、`S3`、`OSS` 或 `TENCENT_COS` 时配置对应服务的 S3 兼容端点、桶、签名区域及访问密钥。端点使用 HTTPS，回环联调可用 HTTP。按服务要求选择 `pathStyle` 执行路径式或虚拟主机式寻址。连接测试会用当前密钥签名执行 `HeadBucket`，需具备桶探测权限，文件操作还需要对象读写与删除权限。
- **对象生命周期**。文件记录绑定上传时的配置和 `{tenantId}/{basePath}/{随机对象键}`。更换默认存储仅影响后续上传。云端下载直接读取响应流，预览和打印先按记录大小与 SHA-256 复验。移入回收站只更新元数据，恢复时检查对象，永久删除通过同事务 CAP 消息在提交后执行。仍引用该配置的文件和待删对象会阻止删除配置或变更存储位置。
- **OA 编排**。已发布的设计器节点映射为 Elsa 的 `Sequence`、`Switch`、`Fork` 和审批活动。预览与办理共用活动图，等待任务或同步子流程时将 Elsa 书签、汇聚状态及审批事实保存到租户库 `oa_process_instance.state_json`，与待办、记录、消息和回调同事务提交。每个命令按原发布版恢复，以审批单版本控制并发。无需 Elsa 独立服务、外部脚本引擎或额外数据库。
- **部署前核对**。原版本以云配置名义写入本地的文件不会自动上传到对象桶。旧执行游标也无法作为 Elsa 书签恢复。切换前应在原环境迁移这些文件，办结进行中的审批并留存需要查阅的历史审批记录。新环境可直接空库启动。
- **OA 回调**。审批与回调记录、CAP 事件原子提交。回调使用发布版本的签名配置，凭据不进入消息。命名 HTTP 客户端使用 Polly 超时与熔断，重试由 CAP 延迟消息按企业 `oa.webhook_retries` 配置执行，每次重新签名，以 `X-LuXiu-Event-Id` 标记同一业务事件，接收方应按此标识去重。
- **已有实例切换**。新版本不扫描旧版发件箱或仅有业务记录的待投递审批回调。若有存量待处理事件，请在切换前由原服务排空。自动建表不会删除旧物理表。
- **限流与回调**。验证码、找回密码及外部授权使用固定窗口，签名应用及其端点使用 60 秒滑动窗口。超限返回 429 及 `Retry-After`、`RateLimit-Limit`、`RateLimit-Remaining`、`RateLimit-Reset`，等待时间单位为秒。Webhook、OA 投递、令牌交换和外部验证的 POST 请求禁用传输层自动重试。
- **登录校验**。`captcha.mode` 默认 `ARITHMETIC`，另支持 `ANIMATED`、`ALTCHA` 和 `TURNSTILE`。选用 [ALTCHA v2](https://github.com/altcha-org/altcha-lib-dotnet) 时，由本地组件求解 `GET /api/v1/auth/captcha` 的 `data.challenge`，把 `captchaId` 和完整的 Base64 `payload` 提交至 `POST /api/v1/auth/captcha/verify`。使用返回的 `captchaId` 与 `captchaCode` 完成一次登录，三个请求的企业上下文必须相同。挑战和通行码均一次有效。
- **OIDC**。认证源 `configJson` 要求 `issuer`、`clientId`、`redirectUri` 和包含 `openid` 的 `scope`。默认读取颁发者的 `.well-known/openid-configuration`，可用 `metadataAddress` 指向自定义发现文档。跨源端点需显式配置 `authorizeUrl`、`tokenUrl`、`userInfoUrl` 或 `jwksUri` 对应的完整地址。内网没有发现服务时，改用 `jwks` 公钥对象及 `authorizeUrl`、`tokenUrl`，可选 `userInfoUrl`。私网 HTTPS 来源须由宿主逐一列入 `Oidc:TrustedOrigins`（例如 `Oidc__TrustedOrigins__0=https://login.corp.example`）。保留证书校验并禁用重定向。客户端密钥只通过认证源的 `secret` 字段设置，不能写入 `configJson`。

---

## 配置与本地启动

### 环境端口与配置覆盖顺序

配置按 `appsettings.json` → `appsettings.{Environment}.json` → 环境变量（双下划线，如 `DataSource__Password`）→ 命令行参数 依次覆盖。本机三份环境文件不入库、不随构建复制。

| 环境 | 主库 | Redis 命名空间 | 默认监听 | 常规启动写入 |
| --- | --- | --- | --- | --- |
| Development | `luxiu_dev` | `luxiu:dev` | `127.0.0.1:5180` | 开启 |
| Testing | `luxiu_test` | `luxiu:test` | `127.0.0.1:8180` | 开启 |
| Production（公共默认） | `luxiu` | `luxiu:prod` | `127.0.0.1:9180` | 关闭 |

- `DataSource:DbType`：`0` MySQL、`1` SQL Server、`2` SQLite、`3` Oracle、`4` PostgreSQL。
- `Database:Initialization`：仅当 `AutoUpgrade=true` 且 `PreviewOnly=false` 时允许启动写入；生产首次空库初始化显式开启并配合 `ExitAfterInitialization=true`，完成后关闭。
- 数据根目录 `Storage:Directory` 下的 `keys/` 密钥环与数据库强配对，恢复或迁移环境时必须成对备份。

### 常用命令（在 `server/` 目录执行）

```powershell
# 构建解决方案
dotnet build .\LuXiu.sln

# 运行定向单元测试（默认只跑受影响测试类）
dotnet test .\tests\LuXiu.Tests\LuXiu.Tests.csproj --filter "FullyQualifiedName~<目标测试类>"

# Visual Studio 调试：打开 LuXiu.sln，设 LuXiu.Web.Entry 为启动项目按 F5
# Swagger UI: http://127.0.0.1:5180/swagger
# OpenAPI JSON: http://127.0.0.1:5180/swagger/v1/swagger.json
```

---

## 关联文档

- 架构、表结构、契约与各业务模块详解：[wiki/README.md](../wiki/README.md)
- 配置迁移对照：[配置迁移对照.md](配置迁移对照.md)
- 部署、恢复与工程验收：[ops/部署与恢复.md](../ops/部署与恢复.md)、[ops/工程对照与验收.md](../ops/工程对照与验收.md)

---
title: 后端与数据底座：分层、实体与迁移、OpenAPI 导出、隔离回归测试
module: foundation.backend-data
scope: backend
code_paths:
  - server/LuXiu.sln
  - server/Directory.Build.props
  - server/src/LuXiu.Core/
  - server/src/LuXiu.Application/
  - server/src/LuXiu.Web.Entry/
  - server/tests/LuXiu.Tests/
updated: 2026-12-30
---

# 后端与数据底座：分层、实体与迁移、OpenAPI 导出、隔离回归测试

**一句话结论**：后端是 .NET 10 三工程单向依赖（`Web.Entry → Application → Core`）+ xUnit 隔离集成宿主；结构变更完全由「版本账本迁移 + SqlSugar CodeFirst」驱动，接口契约由 Swagger（XML 注释 + 过滤器）导出并供前端生成类型。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 解决方案与版本 | `server/LuXiu.sln`、`server/Directory.Build.props`（`net10.0`、SqlSugar `5.1.4.222`、Jwt `10.0.16`、Redis `3.6.0`、Swagger `11.0.1`） |
| 平台底座 | `server/src/LuXiu.Core/`（`Modules/{Tenancy,Organization,Configuration,File,Operations,OpenApi,Devtools}`、`Infrastructure/`、`SqlSugar/`、`Localization/`、`SeedData/`、`EventBus/`、`Locking/`、`Entity/Base/`、`Enum/`） |
| 企业业务 | `server/src/LuXiu.Application/`（`Modules/{Collaboration,Oa,Reporting}`、`Infrastructure/BusinessModules.cs`、`Infrastructure/ApplicationSchema.cs`） |
| 宿主 | `server/src/LuXiu.Web.Entry/`（`Program.cs`、`Infrastructure/*`、`Hubs/RealtimeHub.cs`、`appsettings*.json`、`Properties/launchSettings.json`） |
| 迁移 | `server/src/LuXiu.Core/SqlSugar/Migrations/{ISchemaMigration,ISchemaPlan,SchemaMigrationRunner}.cs` + `ApplicationSchema.For` |
| 测试 | `server/tests/LuXiu.Tests/`（63 个测试文件，`Host` 夹具在 `ApiTests.cs`） |
| 说明文档 | `server/README.md`（当前 .NET 后端权威说明）、`server/配置迁移对照.md`（Java → .NET 配置对照） |

## 2. 解决方案分层与模块规范

```mermaid
flowchart LR
  E["LuXiu.Web.Entry<br/>宿主 · 过滤器 · 中间件 · SignalR"] --> A["LuXiu.Application<br/>协作办理 · OA · 报表打印"]
  A --> C["LuXiu.Core<br/>平台模块 · 公共设施 · 种子"]
  T["LuXiu.Tests<br/>xUnit + Mvc.Testing"] --> E
  T -.InternalsVisibleTo.-> A
```

| 工程 | 职责（实查） |
| --- | --- |
| `LuXiu.Core` | 7 个平台模块；`Entity/Base` 与 `Enum` 公共基类/枚举；`SqlSugar` 存储、过滤与迁移；`EventBus`、`Locking`；`Localization`、`SeedData`、`Infrastructure`（`Access`、`Sessions`、`Database`、`Captcha`、`Pagination`、`Workbooks`、`Documents`、`StartupChecks`、`StoragePaths` 等） |
| `LuXiu.Application` | `Collaboration`（公告/消息/通知/工作台）、`Oa`（审批）、`Reporting`（报表/打印）；`BusinessModules.cs` 注册业务服务与平台扩展点；`ApplicationSchema.cs` 组合主库与独立租户库迁移计划 |
| `LuXiu.Web.Entry` | `Program.cs` 启动；`Infrastructure` 装配依赖、认证、异常、OpenAPI、审计过滤器、后台 Worker；`Hubs` 实时通信；`WebApiRegistration` 按 Core → Application 顺序 `AddApplicationPart` 并加载三个程序集的 XML 注释 |
| `LuXiu.Tests` | 领域单测、HTTP 契约、隔离数据库升级与业务回归（`InternalsVisibleTo` 访问 Application 内部类型） |

**模块内部结构（新增模块必须遵循）**：

```text
Modules/<模块>/
├── Api/       HTTP 控制器和路由（继承 Api，声明 [Route] 与 [RequirePermission]）
├── Domain/    纯业务规则与状态机（不碰数据库，配独立单测）
├── Dto/       请求和响应模型
├── Entity/    模块所属数据表实体（[SugarTable] + [SugarColumn]）
├── Enum/      有专属枚举时创建
└── Services/  服务、事件处理器和任务调度
```

长期边界纪律（`server/README.md`）：跨模块联动只能通过公开服务、Core 抽象接口或 `EventBus`，**禁止跨模块直接写入其他模块的实体表**；租户个性化菜单名称/排序/显隐保存在本租户 `sys_menu` 记录中，不破坏「一个根菜单 = 一个模块」。

## 3. 实体、审计字段与数据表全景

### 3.1 实体基类（`LuXiu.Core/Entity/Base`）

| 基类 | 继承 | 关键字段 |
| --- | --- | --- |
| `EntityBaseId` | — | `id`（`long`，接口以十进制字符串传输） |
| `EntityBase` | `EntityBaseId` + `ISoftDelete` | `created_at/by/by_type/by_name`、`updated_at/by/by_type/by_name`、`is_deleted`、`version`（乐观锁） |
| `EntityBaseTenant` | `EntityBase` + `ITenantIdFilter` | 追加 `tenant_id`（受全局过滤器约束） |
| `EntityBaseTenantId` | `EntityBaseId` + `ITenantIdFilter` | 仅追加 `tenant_id` 的流水表（如 `sys_audit_log`） |
| `EntityBaseTenantOrg` | `EntityBaseTenant` | 追加 `org_id`（组织归属，如 `sys_file_object`） |

审计主体由 `Actor` 写入：`USER` / `OPEN_API` / `SYSTEM`（`ActorTypes`）；`created_by_type`、`updated_by_type` 仅服务端填写，更新时保留创建主体。

### 3.2 69 张表按域分组（`[SugarTable]` 实查去重）

| 域 | 表 |
| --- | --- |
| 租户与授权（6） | `sys_tenant`、`sys_tenant_package`、`sys_tenant_feature_grant`、`sys_tenant_feature_grant_history`、`sys_expiry_plan`、`sys_expiry_delivery` |
| 组织与账号（14） | `sys_org`、`sys_pos`、`sys_user`、`sys_user_org`、`sys_user_position`、`sys_user_role`、`sys_user_preference`、`sys_user_shortcut`、`sys_user_identity`、`sys_role`、`sys_role_menu`、`sys_role_org`、`sys_account_challenge`、`sys_account_lock_history` |
| 认证集成（1） | `sys_auth_provider` |
| 系统配置（8） | `sys_menu`、`sys_dict_type`、`sys_dict_data`、`sys_parameter`、`sys_region`、`sys_lang`、`sys_lang_text`、`sys_interface_pack` |
| 文件与存储（2） | `sys_file_object`、`sys_storage_config` |
| 协作办理（6） | `sys_notice`、`sys_notice_read`、`sys_notice_receipt`、`sys_notification`、`sys_notification_rule`、`sys_notification_template` |
| OA 审批（10） | `oa_process_def`、`oa_process_version`、`oa_process_node`、`oa_process_instance`、`oa_process_task`、`oa_process_record`、`oa_process_cc`、`oa_process_delegate`、`oa_process_comment`、`oa_process_delivery` |
| 报表与打印（5） | `sys_report_dataset`、`sys_report_dataset_grant`、`sys_report_definition`、`sys_print_template`、`sys_print_template_version` |
| 运维与审计（8） | `sys_audit_log`、`sys_log_archive`、`sys_log_archive_setting`、`sys_scheduled_task`、`sys_scheduled_task_log`、`sys_instance_pulse`、`sys_event_outbox`、`sys_schema_migration` |
| 开放接口（7） | `sys_open_api_app`、`sys_open_api_key`、`sys_open_api_endpoint`、`sys_open_api_defaults`、`sys_open_api_request`、`sys_open_api_call_log`、`sys_open_api_call_item` |
| 开发工具（2） | `sys_form_schema`、`sys_gen_table` |

## 4. 数据库迁移与种子

### 4.1 版本账本机制（`SchemaMigrationRunner`）

```mermaid
flowchart TB
  S["Store.InitializeTables()"] --> R["SchemaMigrationRunner.For(store).Run()"]
  R --> V1["按 Version 字典序排序；校验版本唯一、Definition 非空"]
  V1 --> V2{"sys_schema_migration 存在?"}
  V2 -- 否且 apply=false --> X["抛 MigrationConflict（只读启动拒绝落后结构）"]
  V2 -- 否 --> C["CodeFirst.InitTables&lt;SchemaMigration&gt;()"]
  V2 -- 是 --> V3["逐条比对 Scope / Version / Checksum<br/>（SHA-256 = Version\\nName\\nDefinition）"]
  V3 -->|不一致 / 未知版本 / 缺口| X
  V3 -->|一致| E["仅执行 steps.Skip(history.Length) 的未登记步骤"]
  E --> A["step.Apply(store) → 写账本（含 DurationMs）"]
```

- 账本作用域：主库 `MAIN`、独立租户库 `TENANT`；共享库租户使用主库账本。
- 已发布版本不得修改（校验和覆盖版本、名称与 `Definition`，声明中需包含完整脚本或变更内容）；DDL 必须可重复执行，数据变更在本地事务内进行；修复失败原因后重启即可续跑。
- 启动串行化：`Bootstrap.AcquireStartupLock` 用分布式锁 `schema:bootstrap` 串行执行；`Database:Initialization` 的 `PreviewOnly` / `ExitAfterInitialization` / `AutoUpgrade` / `CreateDatabase` / `InitializeTables` / `InitializeSeedData` 分别授权（详见 [开发与运维](./dev-and-ops.md)）。

### 4.2 已登记版本（`ApplicationSchema.For` 实查：主库 28 个 / 独立租户库 20 个）

| 范围 | 版本 |
| --- | --- |
| 主库 + 租户库（20） | `20261216_001` Baseline、`20261216_002` Actor types、`20261216_003` Event outbox、`20261216_005` Protected signing keys、`20261216_006` Notification rules、`20261216_008` Login policy and notice files、`20261216_011` Organization and account workflows、`20261216_013` Tenant policies、`20261216_015` File ownership, recycling and notice reading、`20261216_016` Published print bindings、`20261216_019` Open API governance、`20261222_001` Account directory fields、`20261223_001` Audit client metadata、`20261223_003` Upgrade built-in captcha mode、`20261224_001` Workspace preferences and menu tabs、`20261226_001` Tenant approval processes and published forms、`20261226_002` Approval orchestration, evidence and signed callbacks、`20261227_001` Arithmetic captcha default、`20261229_001` Independent approval serial numbers、`20261229_002` Built-in interface text baseline |
| 仅主库（8） | `20261216_004` Task history、`20261216_007` Tenant features and operations、`20261216_009` Log archive、`20261216_012` Expiry reminders、`20261216_014` Localization and dictionaries、`20261216_017` Dataset grants、`20261216_018` Audit, scheduler and generator、`20261223_002` Tenant login background |

> 实查备注：代码中**没有** `20261216_010` 版本；账本校验按顺序严格比对，因此任何库都不会登记该版本。

`20261229_001` 在主库和独立租户库执行 [ApprovalSerialUpgrade.Apply](../../server/src/LuXiu.Application/Infrastructure/ApprovalSerialUpgrade.cs)。按物理库扫描，主库覆盖共享库企业。实例和站内通知分别按主键升序每批读取 200 条。

- 仅当 `OA-` 后为至少 15 位、无前导零、可解析为 `long` 且等于该实例主键的数字时，才按实例 `CreatedAt` 的上海日期生成新单号。短号、自定义号和已升级单号保留。
- 通知限定 `Inbox.ApprovalTypes` 中的 `OA_APPROVAL`、`OA_CC`、`OA_RETURN`、`OA_FINISHED` 和 `OA_REMINDER`。解析摘要首个分隔符（空格、间隔号、空格）前的旧单号，以通知租户和单号中的实例 ID 联合查找，仅替换已匹配的前缀。跨租户、无匹配或格式不符的摘要不改。
- 只更新 `oa_process_instance.serial_no` 和 `sys_notification.summary`，保留摘要后文、流程版本及审计字段。即使实例已先更新，重试仍可从旧摘要定位新单号。[OaUpgradeTests.cs](../../server/tests/LuXiu.Tests/OaUpgradeTests.cs) 覆盖跨批次、共享库与独立库、重复执行及升级后继续审批。

`20261229_002` 在主库和独立租户库对 [InterfacePack](../../server/src/LuXiu.Core/Modules/Configuration/Entity/InterfacePack.cs) 执行 `InitializeModels`，增加可空的 `sys_interface_pack.seed_snapshot`（`longtext`，不参与 JSON 序列化）。这一步只更新结构。允许补种时才按租户合并词条，见[内置语言包升级](../modules/system-config.md)。

### 4.3 种子（`Bootstrap.Initialize` 实查顺序）

`ParameterSeed` → 平台租户与超管（`PlatformSeed`，仅当平台租户不存在）→ `LanguageSeed` → `StorageSeed` → 各 `IModuleSeed`（`ReportDatasetSeed`、`NotificationSeed`）→ `ScheduledTaskSeed` → `OpenCatalog.Seed` → `MenuSeed` → `DictionarySeed`。平台补种不重置管理员口令。

允许启动写入且打开 `InitializeSeedData` 时，`Bootstrap` 对平台及所有启用的共享库、独立库企业执行 `DictionarySeed.Apply`。逐一检查 81 组内置字典（含 69 组枚举），缺组时创建类型和初始项。已有组仅为系统枚举按类型和值补缺项，保留可维护字典的增删改。字典补种只有新增类型或选项时，才在事务提交后通过 `revision.Invalidate(db.Owner)` 刷新对应数据域的字典缓存版本。

`Bootstrap.Initialize` 对启用的独立库先执行 `StartupChecks.Prepare`，共享库企业共用主库结构。`PreviewOnly` 关闭、`AutoUpgrade` 或 `ExitAfterInitialization` 至少一项开启且 `InitializeSeedData` 开启时，两类启用企业按以下顺序补种。

1. `MenuSeed.Apply` 仅修复[已有内置菜单的图标](../modules/iam-and-tenant.md)，不增减授权。
2. `ParameterSeed.Apply` 补缺失参数，`LanguageSeed.Apply` 分别合并内置语种的发布包和草稿。
3. `DictionarySeed.Apply` 补齐字典，`ScheduledTaskSeed.EnsureApproval` 检查审批任务。
4. [Bootstrap.Initialize](../../server/src/LuXiu.Core/Infrastructure/Bootstrap.cs) 依次调用已注册模块的 `IModuleSeed.UpgradeTenant(store)`。目前由 `ReportDatasetSeed` 修复原始列清单，不为既有企业新增数据集。

[工程铁律二.1](../../AGENTS.md) 要求空库初始化优先。架构、表结构、菜单、字典、参数、词条包和业务种子改动都要先保证零表零数据的主库可直接初始化，并能新建共享库与独立库企业。随后验证既有企业升级可重复执行、保留自定义项，并在数据变化后刷新相关缓存。

[IModuleSeed](../../server/src/LuXiu.Core/SqlSugar/Migrations/ISchemaPlan.cs) 的三个入口分别是平台启动事务中的 `Apply(main)`、[开户快照](../../server/src/LuXiu.Core/SeedData/TenantSnapshot.cs)中的 `CopyTo(snapshot)` 和既有企业启动时的 `UpgradeTenant(store)`。后两者默认无操作。[内置报表数据集列清单](../modules/reporting-and-datasets.md)由业务种子修正，无需新增迁移版本。

`NotificationSeed` 的补种与开户复制仅适用于双语通知模板。各租户自行保存投递规则，未配置时不入队。详见[通知规则](../modules/ops-and-audit.md)。

## 5. 事件总线、锁与后台 Worker

| 能力 | 实现 | 关键规则 |
| --- | --- | --- |
| 领域事件 | `LuXiu.Core/EventBus/*`（`EventPublisher`、`EventQueue`、`EventPump`、`EventRegistration`、`RetryEventHandlerExecutor`） | 在 `Store.Atomic` 内 `Publish`，事件与业务数据同事务写入 `sys_event_outbox`；提交后发内存通道或 Redis List；消费成功同事务删除记录；每 30 秒按库补取最多 100 条；失败按 100/200/400ms 重试，四次失败记错误并保留死信 |
| 分布式锁 | `LuXiu.Core/Locking/{IDistributedLock,RedisDistributedLock,MemoryDistributedLock}.cs` | Redis 租约 60 秒、每 20 秒续期、续期与释放校验持有者；Redis 故障拒绝执行；内存模式仅单进程 |
| 后台 Worker | `NoticeWorker`（轮询 `Operations.Poll`，周期 `min(1000, Notice:TickMs)`）、`ApprovalDeliveryWorker`（审批回调投递）、`RegionSyncWorker`（区划同步）、`SnowIdLease`（发号租约） | 任务频率、锁与暂停状态统一由调度器（`Operations`）控制；`NotificationWorker` 作为 `IHostJobs` 适配运行日志补写与邮件投递 |

## 6. OpenAPI 契约导出

| 环节 | 实现 |
| --- | --- |
| 文档生成 | `WebApiRegistration.AddSwaggerGen`：驼峰参数、三个程序集 XML 注释（含控制器注释）、`ApiContract` 操作过滤器、`AuditSchemaFilter` / `RequiredInputSchemaFilter` / `WorkbenchSchemaFilter` 架构过滤器 |
| 主键类型 | `MapType<long>` 映射为 `string`（`pattern: ^[0-9]+$`），前端不会把雪花 ID 当数字处理 |
| 安全定义 | `Bearer`（HTTP bearer），全局安全要求 |
| 访问地址 | `/swagger`（UI）、`/swagger/v1/swagger.json`（原始文档） |
| 导出方式 | 集成测试设置 `LUXIU_OPENAPI_OUTPUT=<已有目录下的 JSON 完整路径>` 即写出契约（`ApiTests.LoginLogoutAndOpenApi`）；真实服务模式下同目录 `environment-1.json` / `environment-2.json` 记录共享库与独立库验收环境 |
| 错误目录导出 | 设置 `LUXIU_ERROR_CATALOG_OUTPUT=<文件>` 导出以 `error.<CODE>` 为键的 JSON 目录（`ErrorTests.cs`），供前端同步 |
| 前端同步 | `web/scripts/generate_v1_api.mjs`（`pnpm run generate:v1 <openapi.json> [--check]`）→ `web/src/types/v1.generated.ts`（文件头含 SHA-256，`--check` 校验一致性）。当前 350 条路径、462 个方法与路径组合，含错误翻译、审批字典和打印记录选项 |

## 7. 后端隔离回归测试体系

```mermaid
flowchart TB
  X["xUnit 测试"] --> H["Host : WebApplicationFactory&lt;Program&gt;"]
  H --> C1["UseEnvironment(Testing)<br/>内容根 = 测试输出目录（禁止读取源码目录本机配置）"]
  C1 --> D{"LUXIU_TEST_MYSQL=1 ?"}
  D -- 否（默认） --> D1["SQLite：Data Source={Root}/main.db<br/>Redis:InMemory=true"]
  D -- 是 --> D2["MySQL：新建随机库 luxiu_test_&lt;32位GUID&gt;<br/>账号来自 LUXIU_TEST_MYSQL_USER/PASSWORD/PORT"]
  D1 --> K["内存数据保护密钥环（不写共享目录）"]
  D2 --> K
  K --> R{"LUXIU_TEST_REDIS_PORT ?"}
  R -- 是 --> R1["真实 Redis + 命名空间 luxiu:isolated:&lt;GUID&gt;"]
  R -- 否 --> R2["内存会话/锁/修订号"]
  R1 --> W["移除 NoticeWorker / ApprovalDeliveryWorker / NotificationWorker<br/>（用例显式轮询，避免后台竞争）"]
  R2 --> W
  W --> A["断言最终生效配置（DbType / 库名 / Redis 模式与命名空间）"]
  A --> T["Dispose：仅删除本轮创建的库与命名空间键、删除临时目录"]
```

| 事实 | 说明 |
| --- | --- |
| 规模 | 63 个文件，322 处声明（235 个 `[Fact]`、87 个 `[Theory]`）。`BusinessOptionTests.cs` 核对平台、新企业的枚举只读、双语和无默认项。`DictionaryUpgradeTests.cs` 从 22、39、52、71 组四种存量起点分别验证共享库和独立库升级至 81 组、保留自定义项、刷新缓存及重复启动幂等性 |
| 空库与数据集升级 | [EmptyDatabaseBootstrapTests.cs](../../server/tests/LuXiu.Tests/EmptyDatabaseBootstrapTests.cs) 包含两项 `ApiTests` 用例，分别验证零表建库与开户、既有数据集补修。两者都监听再次调用 `Bootstrap.Initialize` 的 SQL，确认各数据域均被检查、无数据或结构写入且字典缓存版本不变 |
| 升级回归 | [MigrationTests.cs](../../server/tests/LuXiu.Tests/MigrationTests.cs) 核对结构和账本。[LanguagePackUpgradeTests.cs](../../server/tests/LuXiu.Tests/LanguagePackUpgradeTests.cs) 验证缓存、回滚、幂等及管理员改动隔离。[MenuIconTests.cs](../../server/tests/LuXiu.Tests/MenuIconTests.cs) 验证开户图标与存量菜单修复范围 |
| 默认形态 | SQLite + 内存 Redis + 内存密钥环，无需外部依赖即可跑通领域与 HTTP 契约 |
| 真实依赖 | `LUXIU_TEST_MYSQL=1`（+ `LUXIU_TEST_MYSQL_USER`、`LUXIU_TEST_MYSQL_PASSWORD`、`LUXIU_TEST_MYSQL_PORT`，默认 3306）与 `LUXIU_TEST_REDIS_PORT`（1024–65535） |
| 安全边界 | 库名必须以 `luxiu_test_` 开头且后缀为 32 位 GUID，删除前再次断言；自动化测试**不会**使用固定 `luxiu_test` 库 |
| 验证码 | 业务夹具通过 `DisableChallengeForFixture` 在首次初始化时关闭 `captcha.enabled`，登录专项与零表初始化用例保留默认验证码配置 |
| 运行命令 | `dotnet test LuXiu.sln --artifacts-path <临时构建目录>` |

### 7.1 空库初始化与既有企业升级双验证

- `EmptyDatabaseBootstrapsPlatformAndBothTenantKindsWithoutRestartWrites` 从隔离的 Testing 宿主启动，不预建表或预置测试数据。`EmptySchemaProbe` 在生产迁移计划接管前确认主库与新建独立库均为零表，共享库企业复用主库。随后对照实体核验表清单和持久化列，检查主库 `MAIN` 28 步、独立库 `TENANT` 20 步且无待执行迁移。
  - 在平台与两类新企业分别使用算术验证码登录，核对当前身份、管理员与根组织、菜单图标（平台 40 条路由、企业 38 条）、102 个参数及空区划。
  - 核对 81 组双语字典、每种语言 3209 个词条及 4 个数据集的预选列和双语来源字段。新语言包的草稿、发布包与种子快照一致。
  - 检查 20 个通知模板、零条通知规则、开放端点策略、定时任务、归档及本地存储初值。
- `DatasetSeedRepairsOnlyOriginalColumnsInExistingStores` 在平台、共享库和独立库构造旧列清单，并在平台升级前另开一家共享库企业。验证副本独立修正，既有数据只更新仍沿用完整旧种子的内置列，自定义列、非内置记录与授权保持原样，已删除或未复制的数据集不补回。

## 8. 常见注意事项与 `AGENTS.md` 红线关联

1. **优先复用主流成熟框架**（`AGENTS.md` 零.1）：开发期不因重构量妥协架构。新增能力先评估成熟库（如报表用 MiniExcel、邮件用 MailKit、验证码用 Lazy.Captcha、清洗用 HtmlSanitizer），引入前向负责人说明选型与主流性。
2. **禁止跨模块直写他人实体表**（`server/README.md` 长期模块边界纪律）：跨模块联动走公开服务、Core 抽象接口或 `EventBus`。
3. **领域规则必须可单测**：含状态流转、权限边界或口径计算的规则放在模块 `Domain/`（如 `NoticeFlow`、`ExpiryCalendar`、`DictionaryRules`、`OrganizationRules`），服务只负责加载数据、取时钟、编排事务。
4. **新增错误码**必须在 `ErrorCodes.cs` 与 `ErrorCatalog.cs` 同步登记常量、HTTP 状态与中英文同名占位符，动态参数用 `Fault.Details` 传递公开元数据（禁止回传绑定器原文或用户输入值）。
5. **公开类型/字段/方法使用中文 XML 文档**：Swagger 依赖 XML 注释，发布时需保留与程序集同名的 XML 文件。
6. **测试不得指向固定库**：真实集成验收使用随机库与随机 Redis 命名空间，禁止在测试中复用开发/生产连接。
7. **IP2Region 离线数据**：发布包 `IP2Region/` 需包含 `ip2region_v4.xdb`、`ip2region_v6.xdb` 与许可证，运行时不请求外部服务。
8. **Git 纪律**（三.4）：未经负责人明确指示，禁止 `git commit` / `git push`。

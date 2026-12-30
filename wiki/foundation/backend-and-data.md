---
title: 后端与数据底座：分层、实体与自动建表、OpenAPI 导出、隔离回归测试
module: foundation.backend-data
scope: backend
code_paths:
  - server/LuXiu.sln
  - server/Directory.Build.props
  - server/src/LuXiu.Core/
  - server/src/LuXiu.Application/
  - server/src/LuXiu.Web.Entry/
  - server/tests/LuXiu.Tests/
updated: 2026-12-31
---

# 后端与数据底座：分层、实体与自动建表、OpenAPI 导出、隔离回归测试

后端依赖顺序为 `LuXiu.Web.Entry → LuXiu.Application → LuXiu.Core`。主库按实体模型自动同步结构并初始化全局基线。企业通过业务键合并配置，独立库只创建带租户过滤的表。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 解决方案与版本 | `server/LuXiu.sln`、`server/Directory.Build.props`（`net10.0`、SqlSugar `5.1.4.222`、Jwt `10.0.16`、Redis `3.6.0`、Swagger `11.0.1`） |
| 公共底座 | `server/src/LuXiu.Core/`（`Modules/{Tenancy,Organization,Configuration,File,Operations,OpenApi,Devtools}`、`Infrastructure/`、`SqlSugar/`、`Localization/`、`SeedData/`、`EventBus/`、`Locking/`、`Entity/Base/`、`Enum/`） |
| 企业业务 | `server/src/LuXiu.Application/`（`Modules/{Collaboration,Oa,Reporting}`、`Infrastructure/BusinessModules.cs`、`Infrastructure/EntitySchemaPlan.cs`） |
| 宿主 | `server/src/LuXiu.Web.Entry/`（`Program.cs`、`Infrastructure/*`、`Hubs/RealtimeHub.cs`、`appsettings*.json`、`Properties/launchSettings.json`） |
| 结构同步 | [EntitySchemaPlan](../../server/src/LuXiu.Application/Infrastructure/EntitySchemaPlan.cs)、[ISchemaPlan](../../server/src/LuXiu.Core/SqlSugar/ISchemaPlan.cs)、[EntitySchemaSync](../../server/src/LuXiu.Core/SqlSugar/EntitySchemaSync.cs) |
| 测试 | `server/tests/LuXiu.Tests/`（61 个测试文件，`Host` 夹具在 `ApiTests.cs`） |
| 运行说明 | [后端入口](../../server/README.md)、[当前配置与环境覆盖](../../server/配置迁移对照.md) |

## 2. 解决方案分层与模块规范

```mermaid
flowchart LR
  E["LuXiu.Web.Entry<br/>宿主 · 过滤器 · 中间件 · SignalR"] --> A["LuXiu.Application<br/>协作办理 · OA · 报表打印"]
  A --> C["LuXiu.Core<br/>公共模块 · 公共设施 · 种子"]
  T["LuXiu.Tests<br/>xUnit + Mvc.Testing"] --> E
  T -.InternalsVisibleTo.-> A
```

| 工程 | 职责（实查） |
| --- | --- |
| `LuXiu.Core` | 7 个公共模块；`Entity/Base` 与 `Enum` 公共基类/枚举；`SqlSugar` 存储、过滤与自动建表；`EventBus`、`Locking`；`Localization`、`SeedData`、`Infrastructure`（`Access`、`Sessions`、`Database`、`Captcha`、`Pagination`、`Workbooks`、`Documents`、`StartupChecks`、`StoragePaths` 等） |
| `LuXiu.Application` | `Collaboration`（公告/消息/通知/工作台）、`Oa`（审批）、`Reporting`（报表/打印）；`BusinessModules.cs` 注册业务服务与公共扩展点；`EntitySchemaPlan.cs` 发现主库与独立库的模型 |
| `LuXiu.Web.Entry` | `Program.cs` 启动；`Infrastructure` 装配依赖、认证、异常、OpenAPI、审计过滤器、后台 Worker；`Hubs` 实时通信；`WebApiRegistration` 按 Core → Application 顺序 `AddApplicationPart` 并加载三个程序集的 XML 注释 |
| `LuXiu.Tests` | 领域单测、HTTP 契约、隔离库结构同步与业务回归（`InternalsVisibleTo` 访问 Application 内部类型） |

**模块内部结构（新增模块必须遵循）**：

```text
Modules/<模块>/
├── Api/       HTTP 路由、鉴权与参数绑定，只注入并调用本层所需服务
├── Domain/    纯业务规则与状态机，禁止依赖数据库、IO、HttpRequest、HttpResponse 或 HttpContext
├── Dto/       请求和响应模型
├── Entity/    模块所属数据表实体（[SugarTable] + [SugarColumn]）
├── Enum/      有专属枚举时创建
└── Services/  调用领域规则，访问本模块实体，管理事务、事件和调度
```

依赖方向为 `Api/ → Services/ → Domain/ & Entity/`。两个产品程序集共 63 个 `Api/` 控制器文件，合并分部类型后是 49 个控制器。按构造参数类型和领域类型引用检查，控制器直接注入 `Database` 和直接调用 `Domain/` 均为 0。例见 [NotificationRulesController](../../server/src/LuXiu.Application/Modules/Collaboration/Api/NotificationRulesController.cs) 调用 [NotificationRules](../../server/src/LuXiu.Application/Modules/Collaboration/Services/NotificationRules.cs)，服务调用 [NotificationPolicy](../../server/src/LuXiu.Application/Modules/Collaboration/Domain/NotificationPolicy.cs) 校验业务规则，再由服务持久化实体。

跨模块联动通过公开服务、Core 抽象接口或 `EventBus`，禁止直接读写其他模块的实体表。菜单树由宿主统一维护。企业通过功能授权和角色选择节点，通过业务译文覆盖可见菜单的名称。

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

### 3.2 实体与表清单

| 域 | 表 |
| --- | --- |
| 宿主品牌、租户与授权（7） | `sys_system_branding`、`sys_tenant`、`sys_tenant_package`、`sys_tenant_feature_grant`、`sys_tenant_feature_grant_history`、`sys_expiry_plan`、`sys_expiry_delivery` |
| 组织与账号（14） | `sys_org`、`sys_pos`、`sys_user`、`sys_user_org`、`sys_user_position`、`sys_user_role`、`sys_user_preference`、`sys_user_shortcut`、`sys_user_identity`、`sys_role`、`sys_role_menu`、`sys_role_org`、`sys_account_challenge`、`sys_account_lock_history` |
| 认证集成（1） | `sys_auth_provider` |
| 系统配置（8） | `sys_menu`、`sys_dict_type`、`sys_dict_data`、`sys_parameter`、`sys_region`、`sys_lang`、`sys_lang_text`、`sys_interface_pack` |
| 文件与存储（2） | `sys_file_object`、`sys_storage_config` |
| 协作办理（6） | `sys_notice`、`sys_notice_read`、`sys_notice_receipt`、`sys_notification`、`sys_notification_rule`、`sys_notification_template` |
| OA 审批（10） | `oa_process_def`、`oa_process_version`、`oa_process_node`、`oa_process_instance`、`oa_process_task`、`oa_process_record`、`oa_process_cc`、`oa_process_delegate`、`oa_process_comment`、`oa_process_delivery` |
| 报表与打印（5） | `sys_report_dataset`、`sys_report_dataset_grant`、`sys_report_definition`、`sys_print_template`、`sys_print_template_version` |
| 运维与审计（8） | `sys_audit_log`、`sys_log_archive`、`sys_log_archive_setting`、`sys_scheduled_task`、`sys_scheduled_task_log`、`sys_task_progress`、`sys_instance_pulse`、`sys_event_outbox` |
| 开放接口（7） | `sys_open_api_app`、`sys_open_api_key`、`sys_open_api_endpoint`、`sys_open_api_defaults`、`sys_open_api_request`、`sys_open_api_call_log`、`sys_open_api_call_item` |
| 开发工具（2） | `sys_form_schema`、`sys_gen_table` |

## 4. 自动结构同步与全局种子

### 4.1 物理库与启动顺序

[EntitySchemaPlan](../../server/src/LuXiu.Application/Infrastructure/EntitySchemaPlan.cs) 反射扫描 Core 和 Application 的具体类，按完整类型名排序。`ISchemaPlan.ExpectedTables(main)` 为主库返回全部 70 个 `[SugarTable]` 模型，为独立库返回实现 `ITenantIdFilter` 的 61 个模型。两者分别有 79、70 个显式声明的二级索引。上表第一行的 7 张表以及 `sys_menu`、`sys_instance_pulse` 只在主库建立。共享库企业使用主库的业务表，查询固定按当前企业过滤。

[Bootstrap.Initialize](../../server/src/LuXiu.Core/Infrastructure/Bootstrap.cs) 以系统身份取得 `schema:bootstrap` 租约，在租约和启动时间预算内按以下顺序工作。

1. [StartupChecks.Prepare](../../server/src/LuXiu.Core/Infrastructure/StartupChecks.cs) 连接主库。`AutoUpgrade=true` 且 `PreviewOnly=false` 才允许常规启动写入。`CreateDatabase` 控制 MySQL 主库缺库时的创建，`InitializeTables` 控制结构同步，`InitializeSeedData` 控制全局种子。各开关的组合与独立库开户例外见[配置说明](../../server/配置迁移对照.md)。
2. [EntitySchemaSync.InitTable](../../server/src/LuXiu.Core/SqlSugar/EntitySchemaSync.cs) 比对表清单、非忽略列、可空性、类型、字符宽度、MySQL 物理列注释和声明索引。缺表或结构有差异才调用 `Store.InitializeModels`。仅注释不同则在 MySQL 上单独修正注释。索引按名称补缺，沿用声明的唯一性、列顺序与升降序。额外物理表、列保留。
3. 允许补种时，`Bootstrap.InitSeedData` 在一个主库事务内依次执行模块种子。随后对启用且有效的独立库企业逐库检查结构。共享库无需重复建表。新建或重新启用独立库企业时也要检查目标库。
4. 同一模型再次启动时无结构差异，不执行 DDL。只读核验发现缺项或定义差异时返回 `MIGRATION_CONFLICT`，按 `table`、`kind`、`name` 定位表、列、列注释或索引。`PreviewOnly` 禁止写入，即使关闭普通结构检查也会执行预检。

[SafeMySqlCodeFirst](../../server/src/LuXiu.Core/SqlSugar/SafeMySqlCodeFirst.cs) 与 [AuditSqliteCodeFirst](../../server/src/LuXiu.Core/SqlSugar/AuditSqliteCodeFirst.cs) 处理有数据表的非空列变更。`EntitySchemaSync.InitialValue` 优先使用列声明的默认值，再按类型提供空字符串、Unix 纪元、JSON 空数组或空对象、数值零等物理填充值。这些值仅供结构同步，表单仍须遵守参数与字典默认项规则。

### 4.2 种子发现与空库初值

[BusinessModules](../../server/src/LuXiu.Application/Infrastructure/BusinessModules.cs) 扫描两个程序集的具体 `IModuleSeed` 实现，先按 [SeedOrder](../../server/src/LuXiu.Core/SeedData/SeedOrder.cs) 升序，再按完整类型名排序。未标顺序的排在最后。`SeedId.For<T>` 按实体类型名与稳定业务键生成内置标识。正常启动和首次建库共用 `Apply(main)`，无需人工编排升级步骤。

共 11 个种子模块。前 8 个直接实现 `IModuleSeed`，后 3 个通过 [ISqlSugarEntitySeedData<T>](../../server/src/LuXiu.Core/SeedData/ISqlSugarEntitySeedData.cs) 接入同一流程。泛型接口继承 `IModuleSeed`，两种注册解析到同一作用域实例。其 `HasData()` 产生带确定性主键的单表记录，校验标识非零且不重复，剔除库中已有主键后才批量新增。管理员已保存的规则、模板和数据集不随重启被覆盖。

| 顺序 | 模块 | 空库初值 |
| --- | --- | --- |
| 10 | `ParameterSeed` | 102 个参数，含密码最短长度与会话限制 |
| 20 | `SystemSeed` | 宿主品牌、根组织和唯一超管。`sys_tenant` 为零行，已有品牌时不重建管理员 |
| 30 | `LanguageSeed` | 两种内置语种，界面词条各 3201 键 |
| 40 | `StorageSeed` | 宿主本地默认存储 |
| 50 | `ScheduledTaskSeed` | 9 个定时任务与 1 份归档策略 |
| 60 | `OpenCatalog` | 72 项端点策略及 1 份开放应用默认策略 |
| 70 | `MenuSeed` | 全局菜单 93 个节点，其中 10 个分组、40 个路由和 43 个按钮 |
| 80 | `DictionarySeed` | 80 组、309 项，含 68 组只读枚举 |
| 90 | `ReportDatasetSeed` | 4 个内置数据集，目录预选列排除 `id` 并保留 `orgId` |
| 100 | `NotificationSeed` | 5 条全局生效规则，按业务类型生成标识，企业继承时清除宿主回调凭据和开关 |
| 110 | `NotificationTemplateSeed` | 5 种业务 × 2 渠道 × 2 语种共 20 份模板。两类通知种子见[声明](../../server/src/LuXiu.Application/Modules/Collaboration/Services/NotificationSeed.cs) |

### 4.3 全局基线与企业覆盖

十类可继承配置按业务用途划分。12 个实体继承 `BaselineEntry`，界面包和区划另按各自规则合并。全局菜单单独授权，企业根组织、管理员和本地存储由开户流程创建。

| 配置 | 生效与隔离规则 | 恢复范围 |
| --- | --- | --- |
| 字典 | 共享系统分组，按类型与值叠加企业项，枚举只读 | 可维护选项，保留同组自建项 |
| 参数 | 内置参数按编码合并，受保护配置禁止覆盖 | 单个可覆盖参数 |
| 语言与译文 | 语种目录按编码合并，界面包存草稿和发布增量，业务译文按目标、字段及语种定位 | 语种、整包、单键或业务译文 |
| 行政区划 | 空库无区划种子。企业无自有区划时读取全局同步结果 | 清除本企业区划，整套恢复 |
| 通知规则 | 5 类规则按业务类型继承，Webhook 地址与开关仅限本域 | 单一业务类型 |
| 通知模板 | 以业务类型、渠道、语种区分 20 份模板 | 一份模板 |
| 报表数据集 | 4 个内置来源按编码合并，授权受数据集与来源权限共同限制 | 内置数据集及相关授权增量 |
| 开放策略 | 全局默认额度与端点策略独立。企业仅能覆盖企业域端点 | 默认额度或单个端点 |
| 归档策略 | 按域读取生效策略，保存时可保留调度 | 策略与关联任务 |
| 定时任务 | 企业继承业务任务定义，执行进度分域存放，系统任务仅宿主管理 | 单项业务任务及关联配置 |

[12 项 POST 恢复接口](api-and-errors.md)均无请求体。业务译文另用 `DELETE /api/v1/lang-texts/{id}`。新建表单和请求缺省值的限制不改变已有数据库种子。

[Database](../../server/src/LuXiu.Core/Infrastructure/Database.cs) 将企业 `Store.Global` 关联到主库宿主域。开户创建企业与功能授权、企业根组织、专用管理员和本地存储，配置表保持空白。业务查询直接读取合并结果，详见[企业开户](../modules/iam-and-tenant.md)。

- [Store.Effective](../../server/src/LuXiu.Core/SqlSugar/Baseline.cs) 先取允许共享的全局记录，再按 `SettingKey()` 合并当前企业行。可用不变业务键预筛选，状态、标签、排序和分页在合并后处理。覆盖项对外沿用全局 ID，`isOverridden` 与 `canReset` 标明是否可恢复。
- `Store.SaveSetting` 首次修改基线时创建本企业覆盖行，后续用本地标识和版本更新。`Store.Reset` 校验归属与版本，只删除匹配的覆盖行，重新读取当前全局值。企业自建记录与宿主记录不能按此方式删除。区划、词条包和关联任务按各自业务规则恢复，见[恢复接口清单](api-and-errors.md)。
- [IDictionaryRevision.Stamp](../../server/src/LuXiu.Core/Infrastructure/DictionaryRevision.cs) 使用 `(globalRev, tenantRev)` 双层修订号。企业缓存标记为 `全局修订号:本企业修订号`，宿主第二段固定为 0。全局变更使所有继承方失效，企业变更只影响本企业。`DictionaryService`、`RuntimeSettings` 与 `Translations` 都使用该标记。
- [Store.Invalidate](../../server/src/LuXiu.Core/SqlSugar/Store.cs) 在事务内按域去重并于提交后递增修订号，事务外立即递增。`RedisRevision` 在命名空间下使用 `:rev:global` 与 `:rev:tenant:{tenant}` 跨节点共享计数，`MemoryRevision` 只在当前进程生效。
- [界面词条](../modules/system-config.md)分别存草稿和已发布增量。全局菜单按授权实时过滤。任务定义与企业执行进度分表保存，见[任务与审计](../modules/ops-and-audit.md)。

## 5. 事件总线、锁与后台 Worker

| 能力 | 实现 | 关键规则 |
| --- | --- | --- |
| 领域事件 | `LuXiu.Core/EventBus/*`（`EventPublisher`、`IEventQueue`、`EventPump`、`EventRegistration`、`RetryEventHandlerExecutor`） | 在 `Store.Atomic` 内 `Publish`，事件与业务数据同事务写入 `sys_event_outbox`；提交后发内存通道或 Redis List；消费成功同事务删除记录；每 30 秒按库补取最多 100 条；失败按 100/200/400ms 重试，四次失败记错误并保留死信 |
| 分布式锁 | `LuXiu.Core/Locking/{IDistributedLock,RedisDistributedLock,MemoryDistributedLock}.cs` | Redis 租约 60 秒、每 20 秒续期、续期与释放校验持有者；Redis 故障拒绝执行；内存模式仅单进程 |
| 后台 Worker | `NoticeWorker`（轮询 `Operations.Poll`，周期 `min(1000, Notice:TickMs)`）、`ApprovalDeliveryWorker`（审批回调投递）、`RegionSyncWorker`（区划同步）、`SnowIdLease`（发号租约） | 任务频率、锁与暂停状态统一由调度器（`Operations`）控制；`NotificationWorker` 作为 `IHostJobs` 适配运行日志补写与邮件投递 |

## 6. OpenAPI 契约导出

| 环节 | 实现 |
| --- | --- |
| 文档生成 | `WebApiRegistration.AddSwaggerGen`：驼峰参数、三个程序集 XML 注释（含控制器注释）、`ApiContract` 操作过滤器、`AuditSchemaFilter` / `RequiredInputSchemaFilter` / `WorkbenchSchemaFilter` 架构过滤器 |
| 主键类型 | `MapType<long>` 映射为 `string`（`pattern: ^[0-9]+$`），前端不会把雪花 ID 当数字处理 |
| 安全定义 | `Bearer`（HTTP bearer），全局安全要求 |
| 访问地址 | `/swagger`（UI）、`/swagger/v1/swagger.json`（原始文档） |
| 导出方式 | 集成测试设置 `LUXIU_OPENAPI_OUTPUT=<已有目录下的 JSON 完整路径>` 即写出契约（`ApiTests.LoginLogoutAndOpenApi`）；在同一输出设置下，另运行 `NotificationRulesProtectSecretsAndGovernActualDelivery` 并启用真实 MySQL 与 Redis，才会在同目录写出共享库与独立库的环境记录 `environment-1.json`、`environment-2.json` |
| 错误目录导出 | 设置 `LUXIU_ERROR_CATALOG_OUTPUT=<文件>` 导出以 `error.<CODE>` 为键的 JSON 目录（`ErrorTests.cs`），供前端同步 |
| 前端同步 | `web/scripts/generate_v1_api.mjs` 生成或校验 `web/src/types/v1.generated.ts`。以 OpenAPI 3.0.4 对照 364 条路径、476 个方法与路径组合，文件头记录源文件的 SHA-256 |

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
| 规模 | 61 个测试文件，327 处声明（242 个 `[Fact]`、85 个 `[Theory]`）。参数化用例展开后单独计数 |
| 自动建表 | [EntitySchemaTests.cs](../../server/tests/LuXiu.Tests/EntitySchemaTests.cs) 验证预检、类型与列宽、非空列、额外列保留、MySQL 列注释、索引及独立库重新启用 |
| 身份与基线 | [SystemIdentityTests.cs](../../server/tests/LuXiu.Tests/SystemIdentityTests.cs) 验证宿主、域名和双主体审计。[GlobalBaselineTests.cs](../../server/tests/LuXiu.Tests/GlobalBaselineTests.cs) 验证覆盖与恢复、缓存隔离、词条增量及两类企业的任务执行 |
| 规则隔离 | [NotificationRuleTests.cs](../../server/tests/LuXiu.Tests/NotificationRuleTests.cs) 验证五类种子、恢复权限、密文用途、试投递与实际入队，覆盖两类企业均不继承宿主 Webhook |
| 默认形态 | SQLite + 内存 Redis + 内存密钥环，无需外部依赖即可跑通领域与 HTTP 契约 |
| 真实依赖 | `LUXIU_TEST_MYSQL=1`（+ `LUXIU_TEST_MYSQL_USER`、`LUXIU_TEST_MYSQL_PASSWORD`、`LUXIU_TEST_MYSQL_PORT`，默认 3306）与 `LUXIU_TEST_REDIS_PORT`（1024–65535） |
| 安全边界 | 库名必须以 `luxiu_test_` 开头且后缀为 32 位 GUID，删除前再次断言；自动化测试**不会**使用固定 `luxiu_test` 库 |
| 验证码 | 业务夹具通过 `DisableChallengeForFixture` 在首次初始化时关闭 `captcha.enabled`，登录专项与零表初始化用例保留默认验证码配置 |
| 运行命令 | 见[定向测试和验收](dev-and-ops.md)，默认按影响范围筛选 |

### 7.1 零表空库验收

[EmptyDatabaseBootstrapTests.cs](../../server/tests/LuXiu.Tests/EmptyDatabaseBootstrapTests.cs) 中的 `EmptyDatabaseBootstrapsOnceAndNewCompaniesUseGlobalBaselinesWithoutCopies` 先核对主库、宿主超管及空企业列表，再通过接口各开一家共享库和独立库企业，核对以下条件。

- 两类企业均有自己的根组织、专用管理员（888）和本地存储。独立库连接加密，响应为掩码。文件路径以企业 ID 隔离。
- 企业没有字典、参数、语种、词条、通知规则、通知模板、数据集、开放策略、归档策略、任务定义或区划副本。登录后能读取符合权限的全局基线，区划初始为空。
- 记录 SQL 后再次调用 `Bootstrap.Initialize`，验证无结构或数据写入，缓存修订标记保持不变。

## 8. 常见注意事项与 `AGENTS.md` 红线关联

1. **框架选型**遵循 [AGENTS.md](../../AGENTS.md) 零.1。先评估成熟主流框架，其次评估活跃新框架。确无合适方案时才写最小必要代码。引入新库前须向负责人说明并确认。
2. **禁止跨模块直接读写其他模块实体表**（`server/README.md` 长期模块边界纪律）：跨模块联动走公开服务、Core 抽象接口或 `EventBus`。
3. **领域规则必须可单测**：含状态流转、权限边界或口径计算的规则放在模块 `Domain/`（如 `NoticeFlow`、`ExpiryCalendar`、`DictionaryRules`、`OrganizationRules`），服务只负责加载数据、取时钟、编排事务。
4. **新增错误码**必须在 `ErrorCodes.cs` 与 `ErrorCatalog.cs` 同步登记常量、HTTP 状态与中英文同名占位符，动态参数用 `Fault.Details` 传递公开元数据（禁止回传绑定器原文或用户输入值）。
5. **公开类型/字段/方法使用中文 XML 文档**：Swagger 依赖 XML 注释，发布时需保留与程序集同名的 XML 文件。
6. **测试不得指向固定库**：真实集成验收使用随机库与随机 Redis 命名空间，禁止在测试中复用开发/生产连接。
7. **IP2Region 离线数据**：发布包 `IP2Region/` 需包含 `ip2region_v4.xdb`、`ip2region_v6.xdb` 与许可证，运行时不请求外部服务。

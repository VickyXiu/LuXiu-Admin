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
| 解决方案与版本 | [LuXiu.sln](../../server/LuXiu.sln)、[Directory.Build.props](../../server/Directory.Build.props)（`net10.0` 与编译选项）、[Directory.Packages.props](../../server/Directory.Packages.props)（NuGet 中央包管理、传递版本固定）。四个工程 57 条直接引用共 56 个不同包，另固定 `YamlDotNet` 18.1.2。详见[技术栈](../../server/README.md) |
| 公共底座 | `server/src/LuXiu.Core/`（`Modules/{Tenancy,Organization,Configuration,File,Operations,OpenApi,Devtools}`、`Infrastructure/`、`SqlSugar/`、`Localization/`、`SeedData/`、`EventBus/`、`Locking/`、`Entity/Base/`、`Enum/`） |
| 企业业务 | `server/src/LuXiu.Application/`（`Modules/{Collaboration,Oa,Reporting}`、`Infrastructure/BusinessModules.cs`、`Infrastructure/EntitySchemaPlan.cs`） |
| 宿主 | `server/src/LuXiu.Web.Entry/`（`Program.cs`、`Infrastructure/*`、`server/src/LuXiu.Web.Entry/Hubs/RealtimeHub.cs`、`appsettings*.json`、`Properties/launchSettings.json`） |
| 结构同步 | [EntitySchemaPlan](../../server/src/LuXiu.Application/Infrastructure/EntitySchemaPlan.cs)、[ISchemaPlan](../../server/src/LuXiu.Core/SqlSugar/ISchemaPlan.cs)、[EntitySchemaSync](../../server/src/LuXiu.Core/SqlSugar/EntitySchemaSync.cs) |
| 测试 | `server/tests/LuXiu.Tests/`（72 个 C# 文件，`Host` 夹具在 `ApiTests.cs`） |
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
| `LuXiu.Web.Entry` | `Program.cs` 启动，`Infrastructure` 装配认证、缓存、限流、健康检查、调度与事件，`Hubs` 提供实时通信。`WebApiRegistration` 发现 Core 与 Application 控制器并加载三个程序集的 XML 注释 |
| `LuXiu.Tests` | 领域单测、HTTP 契约、隔离库结构同步与业务回归（`InternalsVisibleTo` 访问 Application 内部类型） |

**模块内部结构（新增模块必须遵循）**：

```text
Modules/<模块>/
├── Api/       HTTP 路由、鉴权与参数绑定，只注入和调用 Services 层服务
├── Domain/    纯业务规则与状态机，禁止依赖数据库、IO、HttpRequest、HttpResponse 或 HttpContext
├── Dto/       <资源>Dtos.cs，按资源组织请求和响应模型
├── Entity/    模块所属数据表实体（[SugarTable] + [SugarColumn]）
├── Enum/      有专属枚举时创建
└── Services/  调用领域规则，访问本模块实体，管理事务、事件和调度
```

依赖方向为 `Api/ → Services/ → Domain/ & Entity/`。两个产品程序集共 63 个 `Api/` 控制器文件，合并分部类型后是 49 个控制器。按构造参数类型和领域类型引用检查，控制器直接注入 `Database` 和直接调用 `Domain/` 均为 0。例见 [NotificationRulesController](../../server/src/LuXiu.Application/Modules/Collaboration/Api/NotificationRulesController.cs) 调用 [NotificationRuleService](../../server/src/LuXiu.Application/Modules/Collaboration/Services/NotificationRuleService.cs)，服务调用 [NotificationPolicy](../../server/src/LuXiu.Application/Modules/Collaboration/Domain/NotificationPolicy.cs) 校验业务规则，再由服务持久化实体。

生产代码共 465 个 C# 文件。模块内 `Services/` 共 140 份文件，含 109 份服务与映射配置、16 份接口、7 份 `*Job.cs`、4 份 `*Handler.cs`、4 份 `*Seed.cs`。46 份 `*Dtos.cs` 按资源归集 274 个类型（266 个 record、7 个 class 和 1 个 enum）。主服务名与对应控制器资源对齐，实体与专属枚举用单数。领域文件按规则、策略、流程和计划命名，具体约束以 [AGENTS.md](../../AGENTS.md) 为准。

跨模块联动通过公开服务、Core 抽象或事件，禁止直接读写其他模块的实体表。菜单树由宿主统一维护。企业通过功能授权和角色选择节点，通过业务译文覆盖可见菜单名称。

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
| 宿主品牌、账号路由、租户与授权（8） | [`sys_account_directory`](../../server/src/LuXiu.Core/Modules/Tenancy/Entity/AccountDirectory.cs)、`sys_system_branding`、`sys_tenant`、`sys_tenant_package`、`sys_tenant_feature_grant`、`sys_tenant_feature_grant_history`、`sys_expiry_plan`、`sys_expiry_delivery` |
| 组织与账号（14） | `sys_org`、`sys_pos`、`sys_user`、`sys_user_org`、`sys_user_position`、`sys_user_role`、`sys_user_preference`、`sys_user_shortcut`、`sys_user_identity`、`sys_role`、`sys_role_menu`、`sys_role_org`、`sys_account_challenge`、`sys_account_lock_history` |
| 认证集成（1） | `sys_auth_provider` |
| 系统配置（8） | `sys_menu`、`sys_dict_type`、`sys_dict_data`、`sys_parameter`、`sys_region`、`sys_lang`、`sys_lang_text`、`sys_interface_pack` |
| 文件与存储（2） | `sys_file_object`、`sys_storage_config` |
| 协作办理（6） | `sys_notice`、`sys_notice_read`、`sys_notice_receipt`、`sys_notification`、`sys_notification_rule`、`sys_notification_template` |
| OA 审批（10） | `oa_process_def`、`oa_process_version`、`oa_process_node`、`oa_process_instance`、`oa_process_task`、`oa_process_record`、`oa_process_cc`、`oa_process_delegate`、`oa_process_comment`、`oa_process_delivery` |
| 报表与打印（5） | `sys_report_dataset`、`sys_report_dataset_grant`、`sys_report_definition`、`sys_print_template`、`sys_print_template_version` |
| 运维与审计（7） | `sys_audit_log`、`sys_log_archive`、`sys_log_archive_setting`、`sys_scheduled_task`、`sys_scheduled_task_log`、`sys_task_progress`、`sys_instance_pulse` |
| 事务消息回执（1） | [`sys_event_receipt`](../../server/src/LuXiu.Core/EventBus/EventReceipt.cs) |
| 开放接口（7） | `sys_open_api_app`、`sys_open_api_key`、`sys_open_api_endpoint`、`sys_open_api_defaults`、`sys_open_api_request`、`sys_open_api_call_log`、`sys_open_api_call_item` |
| 开发工具（2） | `sys_form_schema`、`sys_gen_table` |

## 4. 自动结构同步与全局种子

### 4.1 物理库与启动顺序

[EntitySchemaPlan](../../server/src/LuXiu.Application/Infrastructure/EntitySchemaPlan.cs) 反射扫描 Core 和 Application 的具体类，按完整类型名排序。`ISchemaPlan.ExpectedTables(main)` 为主库返回全部 71 个 `[SugarTable]` 模型，为独立库返回实现 `ITenantIdFilter` 的 61 个模型。两者分别有 82、70 个显式声明的二级索引。上表第一行的 8 张表以及 `sys_menu`、`sys_instance_pulse` 只在主库建立。共享库企业使用主库的业务表，查询固定按当前企业过滤。

[Bootstrap.Initialize](../../server/src/LuXiu.Core/Infrastructure/Bootstrap.cs) 以系统身份取得 `schema:bootstrap` 租约，在租约和启动时间预算内按以下顺序工作。

1. [StartupChecks.Prepare](../../server/src/LuXiu.Core/Infrastructure/StartupChecks.cs) 连接主库。`AutoUpgrade=true` 且 `PreviewOnly=false` 才允许常规启动写入。`CreateDatabase` 控制 MySQL 主库缺库时的创建，`InitializeTables` 控制结构同步，`InitializeSeedData` 控制全局种子。各开关的组合与独立库开户例外见[配置说明](../../server/配置迁移对照.md)。
2. [EntitySchemaSync.InitTable](../../server/src/LuXiu.Core/SqlSugar/EntitySchemaSync.cs) 比对表清单、非忽略列、可空性、类型、字符宽度、MySQL 物理列注释和声明索引。缺表或结构有差异才调用 `Store.InitializeModels`。仅注释不同则在 MySQL 上单独修正注释。索引按名称补缺，沿用声明的唯一性、列顺序与升降序。额外物理表、列保留。
3. [CapDatabases.Prepare](../../server/src/LuXiu.Core/EventBus/CapDatabases.cs) 检查当前物理库的 CAP 发布表、接收表和按提供程序及配置启用的锁表。缺表且允许写入时调用提供程序初始化。MySQL 和 SQLite 的表名含句点，SQL Server 和 PostgreSQL 单独使用 `cap` 架构，Oracle 使用项目适配。CAP 表不计入 71 / 61 个实体模型。
4. 允许种子写入时，`Bootstrap.InitSeedData` 在主库事务内依次执行种子，再由 [AccountDirectoryService.Reconcile](../../server/src/LuXiu.Core/Modules/Tenancy/Services/AccountDirectoryService.cs) 对齐宿主与有效企业账号目录。共享企业读主库，独立企业先检查目标库，再读取各自可登录账号。独立企业开户或重新启用时也检查目标库。
5. 同一模型再次启动时无结构差异，不执行 DDL。只读核验发现缺项或定义差异时返回 `MIGRATION_CONFLICT`，按 `table`、`kind`、`name` 定位表、列、列注释或索引。`PreviewOnly` 禁止写入，即使关闭普通结构检查也会执行预检。

[SafeMySqlCodeFirst](../../server/src/LuXiu.Core/SqlSugar/SafeMySqlCodeFirst.cs) 与 [AuditSqliteCodeFirst](../../server/src/LuXiu.Core/SqlSugar/AuditSqliteCodeFirst.cs) 处理有数据表的非空列变更。`EntitySchemaSync.InitialValue` 优先使用列声明的默认值，再按类型提供空字符串、Unix 纪元、JSON 空数组或空对象、数值零等物理填充值。这些值仅供结构同步，表单仍须遵守参数与字典默认项规则。

### 4.2 种子发现与空库初值

[BusinessModules](../../server/src/LuXiu.Application/Infrastructure/BusinessModules.cs) 扫描两个程序集的具体 `IModuleSeed` 实现，先按 [SeedOrder](../../server/src/LuXiu.Core/SeedData/SeedOrder.cs) 升序，再按完整类型名排序。未标顺序的排在最后。`SeedId.For<T>` 按实体类型名与稳定业务键生成内置标识。正常启动和首次建库共用 `Apply(main)`，无需人工编排升级步骤。

共 11 个种子模块。前 8 个直接实现 `IModuleSeed`，后 3 个通过 [ISqlSugarEntitySeedData<T>](../../server/src/LuXiu.Core/SeedData/ISqlSugarEntitySeedData.cs) 接入同一流程。泛型接口继承 `IModuleSeed`，两种注册解析到同一作用域实例。其 `HasData()` 产生带确定性主键的单表记录，校验标识非零且不重复，剔除库中已有主键后才批量新增。管理员已保存的规则、模板和数据集不随重启被覆盖。

| 顺序 | 模块 | 空库初值 |
| --- | --- | --- |
| 10 | `ParameterSeed` | 102 个参数，含密码最短长度与会话限制 |
| 20 | `SystemSeed` | 宿主品牌、根组织和唯一超管。`sys_tenant` 为零行，已有品牌时不重建管理员 |
| 30 | `LanguageSeed` | 两种内置语种，界面词条各 3221 键 |
| 40 | `StorageSeed` | 宿主本地默认存储 |
| 50 | `ScheduledTaskSeed` | 9 个定时任务与 1 份归档策略 |
| 60 | `OpenCatalogSeed` | 72 项端点策略及 1 份开放应用默认策略 |
| 70 | `MenuSeed` | 全局菜单 93 个节点，其中 10 个分组、40 个路由和 43 个按钮 |
| 80 | `DictionarySeed` | 80 组、309 项，含 68 组只读枚举 |
| 90 | `ReportDatasetSeed` | 4 个内置数据集，目录预选列排除 `id` 并保留 `orgId` |
| 100 | `NotificationSeed` | 5 条全局生效规则，按业务类型生成标识，企业继承时清除宿主回调凭据和开关 |
| 110 | [NotificationTemplateSeed](../../server/src/LuXiu.Application/Modules/Collaboration/Services/NotificationTemplateSeed.cs) | 5 类业务 × 2 渠道 × 2 语种共 20 份模板，与[规则种子](../../server/src/LuXiu.Application/Modules/Collaboration/Services/NotificationSeed.cs)分开执行 |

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
- [IDictionaryRevision.Stamp](../../server/src/LuXiu.Core/Infrastructure/DictionaryRevision.cs) 使用 `(globalRev, tenantRev)` 双层修订号。企业缓存标记为 `全局修订号:本企业修订号`，宿主第二段固定为 0。全局变更使所有继承方失效，企业变更只影响本企业。`DictionaryService`、`RuntimeSettingService` 与 `TranslationService` 都使用该标记。
- [Store.Invalidate](../../server/src/LuXiu.Core/SqlSugar/Store.cs) 在事务内按域去重并于提交后递增修订号，事务外立即递增。`RedisRevision` 在命名空间下使用 `:rev:global` 与 `:rev:tenant:{tenant}` 跨节点共享计数，`MemoryRevision` 只在当前进程生效。
- [界面词条](../modules/system-config.md)分别存草稿和已发布增量。全局菜单按授权实时过滤。任务定义与企业执行进度分表保存，见[任务与审计](../modules/ops-and-audit.md)。

## 5. 缓存、互斥、消息与后台调度

### 5.1 按使用场景分开存取

| 数据 | 实现与失效方式 |
| --- | --- |
| 字典、参数、译文等业务数据 | [BusinessCache](../../server/src/LuXiu.Core/Infrastructure/BusinessCache.cs) 封装 FusionCache，以命名空间和租户隔离业务键。全局与本域的修订号进入适用的缓存键。共享部署启用 Redis 二级缓存和背板，不在后台异步提交分布式写入，关闭失效后继续使用旧值的选项 |
| 监控与身份发现 | [HealthProbeService](../../server/src/LuXiu.Core/Modules/Operations/Services/HealthProbeService.cs) 和 [OidcService](../../server/src/LuXiu.Core/Modules/Tenancy/Services/OidcService.cs) 使用 HybridCache。业务缓存清理与认证会话撤销是不同操作 |
| 互斥与租约 | [RedisDistributedLock](../../server/src/LuXiu.Core/Locking/RedisDistributedLock.cs) 使用 DistributedLock.Redis，持有期 60 秒，每 20 秒续期，失锁向调用方发出取消信号。发号节点用独立键。单机内存模式使用 `MemoryDistributedLock` |
| 作业计划 | [TaskPlanHostedService](../../server/src/LuXiu.Core/Modules/Operations/Services/TaskPlanHostedService.cs) 与 [TaskRegistryService](../../server/src/LuXiu.Core/Modules/Operations/Services/TaskRegistryService.cs) 管理 Quartz.NET 计划和触发器。手动任务与区划同步使用独立作业，见[调度细节](../modules/ops-and-audit.md) |

### 5.2 一条事务消息的生命周期

1. [EventPublisher](../../server/src/LuXiu.Core/EventBus/EventPublisher.cs) 通过当前 `Store` 的物理事务发布即时或延迟事件。CAP 写入业务所在库，事务由 `Store.Atomic` 提交。回滚时业务变更和待发记录一起撤销。提交后发送失败时，保留持久化记录供 CAP 恢复。
2. [EventRegistration](../../server/src/LuXiu.Core/EventBus/EventRegistration.cs) 以 `Redis:Namespace` 加 `:cap` 区分主题，消费者组追加 `:workers`。共享部署使用 Redis Streams，单机内存模式使用进程内消息队列。两者使用同一套订阅与数据库存储。消费者并行度为 8，`FailedRetryCount` 为 4。
3. [DomainSubscriber](../../server/src/LuXiu.Core/EventBus/DomainSubscriber.cs) 校验工作域与物理库，普通业务订阅（公告分发、缓存失效）与 `sys_event_receipt` 回执在同一事务中处理。外部投递经 `ExternalSubscription<T>` 直接交给处理器，审批回调与对象清理分别使用自身的重复投递保护。对端已执行而本地未确认时仍可能重复投递，外部系统需按业务事件标识去重。
4. [CapDatabases.Visit](../../server/src/LuXiu.Core/EventBus/CapDatabases.cs) 遍历主库与有效独立库，处理重试、延时和回收。共享库只访问一次。`EventPump` 仅在 Testing 跟踪已提交消息的发布和消费确认，便于测试等待断言。

### 5.3 对象映射、输入处理与可选连接

| 入口 | 行为与边界 |
| --- | --- |
| [ServiceRegistration](../../server/src/LuXiu.Web.Entry/Infrastructure/ServiceRegistration.cs) | Mapster 扫描 Core 与 Application 的 `IRegister`，要求显式映射和目标成员来源，启动时编译。作用域内的 `IMapper` 负责站点品牌及岗位、角色选项。筛选权限与数据范围在映射前完成 |
| [组织导入](../../server/src/LuXiu.Core/Modules/Organization/Services/OrganizationImportService.cs) | CsvHelper 处理 UTF-8 CSV 和源行号。工作簿继续使用 MiniExcel，格式与预检要求见[导入规则](api-and-errors.md) |
| [图片处理](../../server/src/LuXiu.Core/Modules/File/Services/ImageProcessingService.cs) | SkiaSharp 核验实际编码、尺寸和像素数。头像与品牌图使用业务层大小限制，见[文件边界](../modules/file-and-storage.md) |
| [AI 网关](../../server/src/LuXiu.Core/Infrastructure/Ai/AiGatewayService.cs) | `AddAiGateway` 接收可选的 `IChatClient` 工厂或使用宿主注册的客户端。关闭或未提供客户端时 `IsAvailable=false`，`GetResponseAsync` 返回 `null`。启用且可用时向 Microsoft.Extensions.AI 客户端转交消息、选项和取消令牌 |
| [MQTT 注册](../../server/src/LuXiu.Core/Infrastructure/Mqtt/MqttRegistration.cs) | 默认关闭，`IMqttPublisher` 断线时发布返回 `false`。启用后 [MqttConnectionService](../../server/src/LuXiu.Core/Infrastructure/Mqtt/MqttConnectionService.cs) 主动连接 Broker，按过滤器去重订阅，断线后重连并重新订阅。发布和订阅请求 QoS 1，回调须可重复执行。事务事件仍经 CAP 处理 |

## 6. OpenAPI 契约导出

| 环节 | 实现 |
| --- | --- |
| 文档生成 | [WebApiRegistration.AddWebApi](../../server/src/LuXiu.Web.Entry/Infrastructure/WebApiRegistration.cs) 调用 `services.AddSwaggerGen`，配置驼峰参数、三个程序集 XML 注释（含控制器注释）、`ApiContract` 操作过滤器、`AuditSchemaFilter` / `RequiredInputSchemaFilter` / `WorkbenchSchemaFilter` 架构过滤器 |
| 主键类型 | `MapType<long>` 映射为 `string`（`pattern: ^[0-9]+$`），前端不会把雪花 ID 当数字处理 |
| 安全定义 | `Bearer`（HTTP bearer），全局安全要求 |
| 访问地址 | `/swagger` 和 `/swagger/v1/swagger.json`。Development、Testing 同时提供 `/scalar`，沿用同一份 v1 JSON 并关闭遥测与 Agent |
| 导出方式 | 集成测试设置 `LUXIU_OPENAPI_OUTPUT=<已有目录下的 JSON 完整路径>` 即写出契约（`ApiTests.LoginLogoutAndOpenApi`）；在同一输出设置下，另运行 `NotificationRulesProtectSecretsAndGovernActualDelivery` 并启用真实 MySQL 与 Redis，才会在同目录写出共享库与独立库的环境记录 `environment-1.json`、`environment-2.json` |
| 错误目录导出 | 设置 `LUXIU_ERROR_CATALOG_OUTPUT=<文件>` 导出以 `error.<CODE>` 为键的 JSON 目录（`ErrorTests.cs`），供前端同步 |
| 前端同步 | `web/scripts/generate_v1_api.mjs` 生成或校验 `web/src/types/v1.generated.ts`。以 OpenAPI 3.0.4 对照 370 条路径、482 个方法与路径组合，文件头记录源文件的 SHA-256 |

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
  R1 --> W["默认不注册 TaskPlanHostedService 的周期计划<br/>保留手动执行、区划作业和 CAP 订阅"]
  R2 --> W
  W --> A["断言最终生效配置（DbType / 库名 / Redis 模式与命名空间）"]
  A --> T["Dispose：仅删除本轮创建的库与命名空间键、删除临时目录"]
```

| 事实 | 说明 |
| --- | --- |
| 规模 | 72 个 C# 文件，含 `OidcFixture.cs` 等辅助代码。71 个文件声明 273 个 `[Fact]`、95 个 `[Theory]`，合计 368 处，参数化后的实际用例数另计 |
| 基础设施 | [FrameworkIntegrationTests](../../server/tests/LuXiu.Tests/FrameworkIntegrationTests.cs)、[InfrastructureReplacementTests](../../server/tests/LuXiu.Tests/InfrastructureReplacementTests.cs)、[EventTests](../../server/tests/LuXiu.Tests/EventTests.cs)、[QuartzTests](../../server/tests/LuXiu.Tests/QuartzTests.cs) 覆盖框架接入与事务、缓存、调度 |
| 边界场景 | [OidcTests](../../server/tests/LuXiu.Tests/OidcTests.cs)、[ObjectStorageTests](../../server/tests/LuXiu.Tests/ObjectStorageTests.cs)、[OaWorkflowTests](../../server/tests/LuXiu.Tests/OaWorkflowTests.cs) 覆盖外部身份、对象存储与工作流 |
| 自动建表 | [EntitySchemaTests.cs](../../server/tests/LuXiu.Tests/EntitySchemaTests.cs) 验证预检、类型与列宽、非空列、额外列保留、MySQL 列注释、索引及独立库重新启用 |
| 身份与基线 | [SystemIdentityTests.cs](../../server/tests/LuXiu.Tests/SystemIdentityTests.cs) 验证宿主、域名和双主体审计。[GlobalBaselineTests.cs](../../server/tests/LuXiu.Tests/GlobalBaselineTests.cs) 验证覆盖与恢复、缓存隔离、词条增量及两类企业的任务执行 |
| 认证与会话 | [LoginRoutingTests](../../server/tests/LuXiu.Tests/LoginRoutingTests.cs) 覆盖目录核对与免选企登录，[TotpTests](../../server/tests/LuXiu.Tests/TotpTests.cs) 覆盖绑定、启停和重放，[SessionTests](../../server/tests/LuXiu.Tests/SessionTests.cs) 覆盖 IP 脱敏与单次查看授权 |
| 适配服务 | [MappingTests](../../server/tests/LuXiu.Tests/MappingTests.cs)、[ImageProcessingTests](../../server/tests/LuXiu.Tests/ImageProcessingTests.cs)、[OptionalIntegrationTests](../../server/tests/LuXiu.Tests/OptionalIntegrationTests.cs) 分别核验显式映射、图像处理与外部集成开关 |
| 规则隔离 | [NotificationRuleTests.cs](../../server/tests/LuXiu.Tests/NotificationRuleTests.cs) 验证五类种子、恢复权限、密文用途、试投递与实际入队，覆盖两类企业均不继承宿主 Webhook |
| 默认形态 | SQLite、内存会话与锁、内存消息传输、内存密钥环。夹具默认关闭周期计划，手动作业仍由 Quartz 执行 |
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

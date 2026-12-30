---
title: 报表与数据集（补充模块）：数据集目录与授权、统计报表、打印模板
module: modules.reporting
scope: fullstack
code_paths:
  - server/src/LuXiu.Application/Modules/Reporting/
  - web/src/modules/reporting/
  - web/src/modules/printing/
updated: 2026-12-30
---

# 报表与数据集（补充模块）：数据集目录与授权、统计报表、打印模板

**一句话结论**　数据集目录、授权和报表定义按当前租户隔离。查询与导出共享字段白名单、分组、聚合、筛选、排序和预算限制，不接受表达式或 SQL。报表也可绑定为打印模板的数据源。

> 本篇为实查后补充的独立核心模块文档（负责人确认的 5 个模块之外）。打印模板与 OA 审批打印的共用机制另见 [OA 审批与流程引擎](./oa-workflow.md) 与 [接口契约与错误体系](../foundation/api-and-errors.md)。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 接口 | `server/src/LuXiu.Application/Modules/Reporting/Api/{ReportsController,ReportDatasetsController,PrintTemplatesController,SignedReportsController,SignedPrintTemplatesController}.cs` |
| 数据集与报表 | `Services/Reports.cs`、`Services/ReportExecution.cs`、`Services/ReportFacts.cs`、`Services/ReportDatasetSeed.cs` |
| 字段计划与字段字典 | `Domain/ReportPlan.cs`、`Domain/ReportFields.cs` |
| 打印 | `Services/Templates.cs`、`Services/PrintRendering.cs`、`Services/PrintRecordOptions.cs`、`Services/ApprovalPrinting.cs`、`Domain/{PrintDocument,PrintPolicy}.cs` |
| 实体与契约 | `Entity/{ReportDataset,ReportDatasetGrant,ReportDefinition,PrintTemplate,PrintTemplateVersion}.cs`、`Dto/{DatasetInputs,ReportInputs,ReportOptions,StaffReport,PrintInputs,PrintPreview}.cs` |
| 菜单与工作台集成 | `Services/Reports.cs`（`IMenuReports.AvailableReports`）、`Collaboration/Services/WorkbenchMetrics.cs`（快捷报表） |
| 前端 | `web/src/modules/reporting/{DefinitionPage,ReportDesigner,ReportCriteria,ReportResults,TemplateDesigner,PrintSnapshot,PrintRecordPicker,BusinessPrint}.vue`、`reportPlan.ts`；`web/src/modules/printing/*` |

## 2. 数据集目录与授权

### 2.1 内置数据集（`ReportDatasetSeed` + `ReportFields`）

| 编码 | 名称 | 来源类型 | 完整来源字段（`ReportFields.Keys`） | 指标 | 需要的权限 |
| --- | --- | --- | --- | --- | --- |
| `organization` | 组织与账号 | `organization` | `id`、`account`、`realName`、`department`、`orgId`、`orgCode`、`orgName`、`status`、`role`、`employeeStatus` | `count` | `user.view` |
| `notices` | 公告与阅读 | `notices` | `id`、`title`、`orgId`、`department`、`status`、`noticeType`、`priority`、`readCount`、`recipientCount`、`readRate` | `count`、`readCount`、`recipientCount`、`readRate` | `notice.view` |
| `files` | 文件与存储 | `files` | `id`、`originalName`、`department`、`orgId`、`state`、`bizType`、`contentType`、`storageBytes` | `count`、`storageBytes` | `file.view` |
| `org_staff_summary` | 组织人员汇总 | `org_staff_summary` | `orgId`、`orgCode`、`orgName`、`totalAccounts`、`enabledAccounts`、`disabledAccounts`、`activeEmployees` | `count` 及上述四项 | `user.view` |

**目录预选列从完整来源字段中筛选。** [ReportDatasetSeed](../../server/src/LuXiu.Application/Modules/Reporting/Services/ReportDatasetSeed.cs) 按各来源的字段顺序生成 `ColumnsJson`（接口字段 `columnsJson`），去掉原始主键 `id` 和以 `Id` 结尾的字段，保留编辑器能映射为组织名称的 `orgId`。四个数据集按表中顺序分别预选 9、9、7、7 列。来源字段仍可供查询和打印使用。此变更不改写已保存的报表定义 `configJson.columns`。

| 时机 | 处理范围 |
| --- | --- |
| 平台初始化与升级 `Apply` | 在空库中创建 4 个内置数据集。后续补齐缺失项，并按下述条件修复已有记录 |
| 共享库与独立库开户 `CopyTo` | [TenantSnapshot](../../server/src/LuXiu.Core/SeedData/TenantSnapshot.cs) 只复制 `GrantConfigured=false` 的数据集，分配新 ID，副本保持未配置授权。即使平台尚未补修，也会在写入前修正匹配的副本，不改平台原件 |
| 启用的既有企业 `UpgradeTenant` | 允许启动补种时，逐一处理共享库与独立库。只修复现有记录，不补建缺失、已删除或开户时因授权未复制的数据集 |

补修要求记录为已知编码的内置数据集，且 `ColumnsJson` 与旧版完整来源字段数组的序列化文本逐字相同，新旧清单确有差异。前三个数据集会去掉 `id`，组织人员汇总原本就不含 `id`。写入时再核对租户、主键、内置标志、未删除状态、版本和原列值，仅更新 `ColumnsJson`。管理员自选列、改过的列序、非内置记录及授权配置均保留。重复执行无新增写入，见[空库与存量回归测试](../../server/tests/LuXiu.Tests/EmptyDatabaseBootstrapTests.cs)。

自建数据集可用上述编码作为 `sourceType`（`ReportFields.Source`：内置取 `code`，自建取小写 `sourceType`），**不接受 SQL**；未识别的来源返回 `DATASET_SOURCE_UNSUPPORTED`。

### 2.2 授权规则

| 规则 | 实现 |
| --- | --- |
| 目录归属 | [Reports.Main](../../server/src/LuXiu.Application/Modules/Reporting/Services/Reports.cs) 使用 `db.Context`，由 `Access` 选择当前租户。`sys_report_dataset` 和 `sys_report_dataset_grant` 都在 `ApplicationSchema.BusinessTables` 中。共享库按租户隔离，独立库在本企业库读写 |
| 可见性 | `Reports.Available()` 同时要求数据集启用、租户可用、当前身份有来源权限。`grant_configured=false` 只跳过名单检查，不绕过租户隔离。显式配置后还须有当前租户的有效授权。内置按 `Code`，自定义按 `SourceType` 确定来源，两类都检查 `ReportFields.Permission` |
| 授权维护 | [ReportDatasetsController.Tenants](../../server/src/LuXiu.Application/Modules/Reporting/Api/ReportDatasetsController.cs) 从主库租户表中只取 `db.Context.Owner` 作为候选。`PUT /api/v1/report-datasets/{id}/grants` 需 `datasets.manage`，传入其他租户会触发 `DATASET_GRANT_INVALID`。保存名单后 `grant_configured=true`，空名单撤销可用资格 |
| 目录来源 | `GET /api/v1/report-datasets/source-options` 只需 `datasets.manage`。`ReportDatasetsController.Sources` 调用 `Reports.Sources`，`data` 为 [ReportSourceOption](../../server/src/LuXiu.Application/Modules/Reporting/Dto/ReportOptions.cs) 数组，不返回租户数据集、授权名单或组织。每项含来源编码 `value`、当前语言名称 `label` 和按定义顺序排列的 `fields: ReportField[]`，字段结构为 `{key,label,numeric}` |
| 标签来源 | [ReportFields.Describe](../../server/src/LuXiu.Application/Modules/Reporting/Domain/ReportFields.cs) 同时提供来源字段、数据集字段和 `Filters` 的名称。`orgId` 为「所属组织 / Organization」，`department` 为「组织名称（文本）/ Organization name (text)」，与 `orgName`「组织名称 / Organization name」区分。见[双语与权限测试](../../server/tests/LuXiu.Tests/ReportingTests.cs) |
| 目录维护 | `GET /api/v1/report-datasets`、`POST /api/v1/report-datasets`、`PUT /api/v1/report-datasets/{id}`、`DELETE /api/v1/report-datasets/{id}`、`GET /api/v1/report-datasets/{id}`、`GET /api/v1/report-datasets/tenant-options`（均需 `datasets.manage`）；内置数据集不可改编码、来源须与编码一致、不可删除（`DATASET_PROTECTED`）；`columnsJson` 必须是合法 JSON（`Documents.Validate`） |
| 隔离验证 | `ReportsUseFullScopedResultForSummaryAndCsv` 覆盖共享库与独立库的隔离及跨租户拒绝。开户复制范围见上节 |

## 3. 报表定义与字段计划

### 3.1 报表定义（`sys_report_definition`，租户隔离）

字段：`code`、`name`、`dataset_id`、`config_json`、`status`、`version`。保存时立即用 `ReportPlan` 校验配置（`REPORT_DEFINITION_INVALID`）。

### 3.2 字段计划（`ReportPlan`）

| 能力 | 规则 |
| --- | --- |
| 分组 | 请求与保存定义只使用 `groupBy`。`ReportPlan` 按请求值、保存值、空数组的顺序取首个非空引用，显式 `[]` 取消分组。前端 `reportPlan.ts`、`ReportDesigner.vue` 与后端均不再从 `dimensions` 读取分组；数量 ≤ `report.max_dimensions`（默认 8）、不可重复、必须是来源字段 |
| 指标 | `metrics`（仅 `count` 与数值字段，`readRate` 自动按 `ratio` 处理）或 `aggregates`（`count`/`min`/`max`/`avg`/`sum`，非 `count` 必须是数值字段；别名须匹配 `\A[A-Za-z][A-Za-z0-9_]{0,63}\z` 且不得与来源字段冲突）；有分组而无指标时自动补 `count` |
| 列 | `columns` 必须是「分组 + 指标」或全部来源字段的子集；数量 ≤64、不可重复、不可为空 |
| 排序 | `sort{key, direction}`，`key` 必须在允许列中，`direction` 为 `ASC`/`DESC` |
| 筛选 | 键必须是来源字段（或 `keyword`，`org_staff_summary` 额外允许 `status`）；值必须是标量且 ≤255 字符；`status`/`state` 按来源做枚举白名单校验；空值表示清除该筛选 |
| 安全 | 只接受字段白名单与受限计划，**不接受表达式或查询文本**；请求参数可覆盖保存的分组/指标/列/排序/筛选 |

### 3.3 执行与预算

```mermaid
flowchart TB
  Q["POST /api/v1/reports/{id}/query 或 /export"] --> A["access.Require(report.view)"]
  A --> B["Check(datasetId)：可用数据集 + 来源权限"]
  B --> C["报表必须启用（REPORT_DISABLED）"]
  C --> D["Limits()：default ≤ maxPageSize ≤ maxExportRows ≤ maxSourceRows，均以平台预算为上限"]
  D --> E["new ReportPlan(source, configJson, request, limits)"]
  E --> F["ReportFacts.Read(plan, summary, english)：按 MaxSourceRows 读事实行，CheckTime 超时"]
  F --> G["summary 汇总（分页前计算）→ plan.Execute(facts, summary)"]
  G --> H{"导出?"}
  H -- 是 --> I["rows > MaxExportRows → REPORT_BUDGET_EXCEEDED；否则整表返回"]
  H -- 否 --> J["query.Slice(rows) 分页"]
  I --> K["StaffReport：范围标签（全部组织/授权范围）、统计时间、汇总、行、分页、列定义"]
  J --> K
```

| 预算参数（租户可调低，平台为上限） | 默认值 |
| --- | --- |
| `report.default_page_size` / `report.max_page_size` | 20 / 200 |
| `report.max_source_rows` / `report.max_export_rows` | 10000 / 5000 |
| `report.max_dimensions` / `report.query_timeout_ms` | 8 / 5000 |

命令超时按 `ceil(queryTimeoutMs / 1000)` 设置，并在读取与执行阶段多次 `CheckTime`；超时或驱动超时统一返回 `REPORT_BUDGET_EXCEEDED`。

### 3.4 接口

| 接口 | 权限 |
| --- | --- |
| `GET /api/v1/reports/options` | `report.view` 或 `report.manage`。`data.sources` 复用目录接口的 `ReportSourceOption[]`，`data.orgs` 为可见组织。`data.datasets` 仅列有权使用的数据集，按实际 `sourceType` 复用来源字段，另含 `metrics` 和 `filters[]`。每项筛选定义为 `{key,label,options?:[{value,label}]}` |
| `GET /api/v1/reports`、`GET /api/v1/reports/{id}` | `report.view` |
| `POST /api/v1/reports`、`PUT /api/v1/reports/{id}`、`DELETE /api/v1/reports/{id}` | `report.manage` |
| `POST /api/v1/reports/{id}/query` | `report.view` |
| `POST /api/v1/reports/{id}/export` | `report.view`（xlsx / csv） |
| `GET /api/v1/reports/limits` | `report.view` / `report.manage` |

`Reports.Options` 与目录列表 `Reports.Catalog` 按 `ReportFields.Source` 返回实际来源。内置组织人员汇总的 `sourceType` 为 `org_staff_summary`。`datasets[].filters[]` 中 `orgId` 标为「所属组织」，使用组织选择器，`department` 标为「组织名称（文本）」，使用文本输入。`Reports.Options` 读取本地化字典。`ReportFields.FilterKeys` 提供 `keyword`、来源字段和组织人员汇总的额外 `status`。`FilterDictionary` 将文件 `state` 映射到 `file_state`，公告 `status` 映射到 `notice_status`，其余状态用 `common_status`。`employeeStatus`、`noticeType`、`priority` 分别用 `employee_status`、`notice_type`、`notice_priority`。`ReportPlan` 在服务端再次校验筛选键和值。

`ReportCriteria.vue` 按接口返回顺序渲染，隐藏 `id`，`orgId` 使用可见组织列表。无选项定义时用文本输入，空选项数组仍是下拉。旧选值已不可见时显示禁用的 `—`，允许清空。`DefinitionPage.vue` 和 `ReportResults.vue` 不以数据集或组织编号代替缺失名称。
| `POST /api/v1/open/reports/{id}/query` | 开放应用签名（`reports.query`） |

导出表头取列标签（重复时回退为列键），枚举与状态通过 `OutputLabels` 映射为当前语言文案，文件由 `Workbooks.Export` 生成（防公式注入、上限 10000 行）。

## 4. 打印模板（与 OA 共用）

| 环节 | 规则 |
| --- | --- |
| 模板 | `sys_print_template`（`code`、`name`、`category`、`paper_size`、`orientation`（`PORTRAIT`/`LANDSCAPE`）、`layout_json`、`binding_json`、`status`、`published_version`、`retired_at`） |
| 版本 | `sys_print_template_version`（`version_no`、`binding_json`、`page_json`、`layout_json`、`published_at`、`published_by_name`）；发布时生成快照，草稿修改不影响已发布内容 |
| 绑定 | `binding.type`：`user` / `org` / `notice` / `file` / `report`（需 `reportId`）/ `oa`（可指定 `definitionId`）；保存与发布均校验绑定权限（`Templates.CanBind`） |
| 业务源 | `GET /api/v1/print-templates/bindings` 返回当前身份可读的业务源字段与「可打印报表」（`Reports.Printable`：启用报表 + 字段计划可用；超出预算或无效的历史定义不可用于新绑定） |
| 业务记录 | `GET /api/v1/print-templates/{id}/record-options` 要求 `print.view` 和来源读取权限，按 `keyword` 分页搜索，返回 `Page<PrintRecordOption>`。`value` 是字符串主键，`label` 是可读名称。省略 `versionId` 时取草稿绑定，传入时使用本模板的发布快照。无绑定或报表绑定返回空页。 |
| 渲染 | `POST /api/v1/print-templates/{id}/render`（`print.view`）：按 `recordId` 或报表 `query` 读取授权数据；`versionId` 可选且必须属于当前模板；退役后仅保留查看与样例预览（`PRINT_RETIRED`） |
| 限额与校验 | `GET /api/v1/print-templates/limits`；`PrintDocument.Validate` 静态校验（详见 [接口契约与错误体系](../foundation/api-and-errors.md)） |
| 开放接口 | `POST /api/v1/open/print-templates/{id}/render`（`prints.render`） |

### 4.1 业务记录选择与权限

`PrintTemplatesController.RecordOptions` 调用 `Templates.RecordOptions`。退役模板拒绝选择。指定 `versionId` 时还要求模板启用、已有发布版本且版本归属匹配。仅投影标识和标签所需字段，不读取正文、表单或文件内容。

| 绑定 | 除 `print.view` 外的授权范围 | 搜索与展示 |
| --- | --- | --- |
| `user` | `user.view`，`users.Visible()` | 姓名、账号 |
| `org` | `dept.view`，`orgs.Visible()` | 组织名称、编码 |
| `notice` | `notice.view`，`notices.ManagedRows()` | 公告标题 |
| `file` | `file.view`，`files.Library(false)` | 原文件名 |
| `oa` | `oa.instance.print`，按 `definitionId` 和本人可读范围过滤 | 标题、流程名、发起人 |

审批按 `OaReader.Printable` 取并集。本人发起需 `oa.instance.view` 或 `oa.start`，本人已激活任务需 `oa.task.view`，本人抄送需 `oa.cc.view`。监控权限不扩大此范围。

`PrintSnapshot.vue` 的草稿预览和 `BusinessPrint.vue` 的指定版本打印共用 `PrintRecordPicker.vue`。弹窗支持搜索、翻页与清除，缺可读名称的记录不能选取。确认后界面显示标签，提交时传 `recordId`。报表使用 `query`。正式渲染始终读取已发布版本，并按当前调用者权限重新取数。

## 5. 前端实现要点

| 能力 | 实现 |
| --- | --- |
| 统一入口 | `reporting/DefinitionPage.vue` 以 `props.resource` 复用于 `report-datasets`、`reports`、`print-templates` 三个路由 |
| 数据集新建与编辑 | `DefinitionPage.vue` 从所选来源的 `fields` 生成必填的列多选框。未选来源时禁用，换来源仅保留仍可选的列。保存时把已选字段键序列化为 `columnsJson` |
| 报表新建与编辑 | 选择数据集后在 `ReportDesigner.vue` 可视化编辑分组、指标、聚合、列、筛选与排序。`validPlan` 拦截空计划和无效组合，保存时序列化为 `configJson`。两种编辑器均不展示原始 JSON 文本框。分组后未选指标时按行计数。含 `role` 字段时显示 `wave.planHint`，其他来源显示 `reports.countHint` |
| 切换数据集 | [planForDataset](../../web/src/modules/reporting/reportPlan.ts) 在编辑回显或切换时保留兼容的分组、指标、聚合和筛选。剔除未支持的键、空白值和无效候选值，再按新输出字段检查列和排序。没有有效配置时留空。执行查询时仍可用空字符串显式清除已保存筛选 |
| 目录与报表下拉 | `DefinitionPage.vue` 在数据集目录独立加载 `source-options`，只显示本地化来源名称。报表选择数据集、分配租户时仅显示名称，不拼接内部码或主键。缺名或不可用的来源显示 `—` |
| 设计选项 | `ReportDesigner.vue` 从 `report_aggregate` 和 `report_sort_direction` 获取聚合与排序选项 |
| 查询与结果 | `ReportCriteria.vue` 依据 `filters` 渲染。`ReportResults.vue` 优先匹配当前字段的 `options`，无选项定义时按字典及本地化标签解析枚举。未知枚举、空值、`id`、缺名组织显示 `—`，普通文本与数值保留。结果表、汇总和分页复用 `mergePagination` 的分页限制 |
| 打印 | `TemplateDesigner.vue`（hiprint 设计器）、`PrintSnapshot.vue`、`BusinessPrint.vue`（业务打印）、`printing/components/HiprintFrame.vue`。纸张与方向选项分别来自 `print_paper_size` 和 `print_orientation`，新建时仅取显式默认项，未配置则留空，纸张和方向选定后才创建画布。版本历史使用紧凑分页表格 |
| 通用模板预览 | [PrintSnapshot.vue](../../web/src/modules/reporting/PrintSnapshot.vue) 打开时显示空态，不预填 `{}`、不自动请求。点击预览才调用 `POST /api/v1/print-templates/{id}/preview`。非 OA 模板可选填样例，空白时不发送 `sampleData`，非空须为 JSON 对象，数组或非法输入在本地拦截。样例或记录改变后清除旧预览，渲染就绪后才能打印。历史版本单独读取已保存版式，见[预览测试](../../web/tests/operationsAndTools.test.ts) |
| 菜单与工作台 | 报表菜单（`menuType=REPORT`）由 `IMenuReports.AvailableReports` 决定可见报表；工作台「快捷报表」按本人近 7 日成功查询次数排序 |

## 6. 常见注意事项与 `AGENTS.md` 红线关联

1. **禁止写死业务数据**（二.1）：报表字段、指标与筛选项来自 `GET /api/v1/reports/options`，聚合与排序方式来自字典；不得在前端硬编码字段清单。
2. **无代码默认值**（二.2）：报表定义的 `configJson` 必须显式提交（必填），不得由前端补默认分组或默认指标。
3. **禁止裸露雪花 ID 与内部枚举码**（一.7）：列标题用 `ReportField.label`（中英双语），状态与枚举用 `OutputLabels` 映射；组织显示名称而非 ID。
4. **禁止手绘业务控件**（一.1）：图表用 ECharts、打印用 hiprint、条码用 JsBarcode/bwip-js。
5. **预算不可静默截断**：超出源行数、导出行数或查询超时一律返回 `REPORT_BUDGET_EXCEEDED`，不得对结果静默截断。
6. **数据范围**：报表执行取 `report.view` 与来源权限的数据范围交集；范围标签明确区分「全部组织」与「授权范围」。
7. **Git 纪律**（三.4）：未经负责人明确指示，禁止 `git commit` / `git push`。

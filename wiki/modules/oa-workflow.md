---
title: OA 审批与流程引擎：24 栅格表单、通用流程引擎与 hiprint 打印
module: modules.oa-workflow
scope: fullstack
code_paths:
  - server/src/LuXiu.Application/Modules/Oa/
  - server/src/LuXiu.Core/Modules/Devtools/Entity/FormSchema.cs
  - server/src/LuXiu.Application/Modules/Reporting/
  - web/src/modules/oa/
  - web/src/modules/devtools/pages/FormBuilderPage.vue
  - web/src/modules/reporting/
updated: 2026-12-31
---

# OA 审批与流程引擎：24 栅格表单、通用流程引擎与 hiprint 打印

OA 将发布版流程、表单权限、选人规则和子流程绑定保存在业务库，使用 Elsa Workflows 3 执行与恢复。用户处理一项待办时，系统按审批批次定位书签，只推进被授权的分支。节点布局由前端 LogicFlow 与 Dagre 处理，流转结果以服务端保存的审批记录为准。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 接口 | `server/src/LuXiu.Application/Modules/Oa/Api/{OaDefinitionsController,OaInstancesController,OaTasksController,OaDelegatesController}.cs` |
| 契约 | `server/src/LuXiu.Application/Modules/Oa/Dto/{OaDefinitionDtos,OaInstanceDtos,OaTaskDtos,OaDelegateDtos}.cs` |
| 实体（10 张 `oa_process_*` 表） | `server/src/LuXiu.Application/Modules/Oa/Entity/{OaDefinition,OaVersion,OaNode,OaInstance,OaTask,OaRecord,OaCc,OaDelegate,OaComment,OaDelivery}.cs` |
| 流程规则与网关 | `Services/OaFlowService.cs` 处理发布校验与表决规则，`Services/OaGatewayService.cs` 将条件、包容和并行节点转换为 Elsa 活动 |
| 执行与恢复 | [OaProcessService](../../server/src/LuXiu.Application/Modules/Oa/Services/OaProcessService.cs) 管理事务与动作。[OaRuntimeService](../../server/src/LuXiu.Application/Modules/Oa/Services/OaRuntimeService.cs) 编排审批活动、任务和子流程。[OaWorkflowService](../../server/src/LuXiu.Application/Modules/Oa/Services/OaWorkflowService.cs) 调用 Elsa 运行器，序列化和校验工作流状态 |
| 选人与候选 | `Services/OaParticipantService.cs`、`Services/OaCandidateService.cs` |
| 表单 | `Services/OaFormService.cs`；表单结构实体 `server/src/LuXiu.Core/Modules/Devtools/Entity/FormSchema.cs`（`sys_form_schema`）；表单接口 `LuXiu.Core/Modules/Devtools/Api/FormSchemasController.cs` |
| 定义与版本 | `Services/OaDefinitionService.cs`、`Services/OaBindingService.cs`（绑定模式、子流程版本锁定） |
| 事务入口与权限边界 | `Services/OaProcessService.cs`（统计与台账导出）、`Services/OaReadService.cs`（详情裁剪）、`Services/OaOutputService.cs`（打印/导出投影）、`Services/OaGraphProjectionService.cs`（只读流程图）、`Services/OaEvidenceService.cs`（佐证与签名） |
| 回调与调度 | `Services/OaWebhookService.cs` 固化配置并发布事件，`Services/OaDeliveryHandler.cs` 负责 CAP 消费和延迟重试，`Services/OaSlaJob.cs` 扫描到期待办 |
| 打印 | `server/src/LuXiu.Application/Modules/Reporting/Services/PrintTemplateService.cs`、`Domain/{PrintDocument,PrintPolicy}.cs`、`Api/PrintTemplatesController.cs` |
| 前端 | [页面与入口](../../web/src/modules/oa/pages/)、[设计器、办理与详情](../../web/src/modules/oa/components/)、[图与表单模型](../../web/src/modules/oa/model/)、[动态选项](../../web/src/modules/oa/composables/useOaOptions.ts)、[表单构建器](../../web/src/modules/devtools/pages/FormBuilderPage.vue) 和 [打印适配](../../web/src/modules/reporting/model/hiprint.ts) |

## 2. 流程模型

### 2.1 定义、版本与节点

| 实体 | 关键字段 |
| --- | --- |
| `oa_process_def`（草稿 + 发布指针） | `code`（租户内唯一）、`name`、`category`（字典 `oa_process_category`）、`form_id`、`print_template_id`、`status`、`published_version`、`remark`、`nodes_json`（草稿树）、`binding_mode`（`FORM_SCHEMA`/`CUSTOM_ROUTE`）、`business_type`、`detail_route`（可含 `{businessKey}`）、`webhook_cipher` |
| `oa_process_version`（发布冻结） | `version_no`、`code`、`name`、`category`、`form_id`、`form_version`、`print_template_version_id`、`form_json`、`nodes_json`、`binding_mode`、`business_type`、`detail_route`、`webhook_cipher`、`children_json`（子流程节点 → 锁定版本 ID） |
| `oa_process_node`（不可变索引） | `process_version_id`、`node_key`、`name`、`node_type`、`parent_key`、`branch_index`、`sort_no`、`config_json`（不含子树） |
| `oa_process_instance` | `definition_id`、`process_version_id`、`process_version`、`form_id`、`form_version`、`serial_no`（租户内唯一的独立业务单号）、`title`、`process_name`、`category`、`initiator_*`、`status`、`finished_at`、`reminded_at`、`data_json`、`state_json`、`binding_mode`、`business_type`、`detail_route`、`business_key`、`parent_instance_id`、`parent_node_key` |
| `oa_process_task` | `instance_id`、`batch_id`、`node_key`、`node_name`、`kind`（`APPROVAL`/`DELEGATE`/`PRE_SIGN`/`POST_SIGN`）、`parent_task_id`、`sort_no`、`original_user_id`、`assignee_id`、`assignee_name`、`status`、`activated_at`、`finished_at`、`claimed_at`、`claim_state`（`OPEN`/`CLAIMED`/`RESERVED`）、`due_at`、`timeout_at` |
| `oa_process_record`（只追加） | `instance_id`、`task_id`、`node_key`、`action`、`operator_id`、`operator_name`、`target_user_id`、`target_node_key`、`comment`、`target_user_name`、`attachment_ids`、`signature_file_id` |
| `oa_process_cc` / `oa_process_comment` / `oa_process_delegate` / `oa_process_delivery` | 抄送与阅读状态、参与人评论、离岗代理、回调投递 |

### 2.2 节点类型与校验（`OaFlowService.Validate`）

| 类型 | 规则 |
| --- | --- |
| `START` | 只能出现在顶层序列第 0 位 |
| `END` | 只能出现在顶层序列最后一位 |
| `APPROVAL` | 必须有 `selector` 与 `emptyPolicy`（`MANAGER`/`ADMIN`/`AUTO_PASS`）；`mode` 为 `OR`/`AND`/`RATIO`/`SEQ`（`RATIO` 时 `ratio` 1–100，其他模式禁止 `ratio`）；可配 `selfPolicy`（`AUTO_APPROVE`/`MANAGER`）、`skipRepeated`、`resubmitMode`（`RESTART`/`DIRECT_BACK`）、`allowedActions`、`signatureRequired`、`candidatePool`（仅 `OR`）、`sla`、`fieldPermissions` |
| `CC` | 必须有 `selector` 与 `emptyPolicy`；字段权限不得为 `EDIT` |
| `CONDITION` / `PARALLEL` / `INCLUSIVE` | 分支数 2–20；`PARALLEL` 分支不得有优先级与条件；`CONDITION`/`INCLUSIVE` 分支优先级必须非负且互不相同，**仅最后一个分支条件为空**（兜底），每分支条件 ≤20 |
| `SUB_PROCESS` | 必须有 `subProcess{definitionId>0, mode: SYNC\|ASYNC, fieldMap?}`；计入「至少一个审批节点」的要求 |

通用约束：节点数 ≥3、首个为 `START`、末个为 `END`；嵌套深度 ≤6；`nodeKey` 大小写不敏感唯一且总数 ≤150；名称 ≤100；非网关节点禁止携带分支；`allowedActions` 必须去重、至少包含 `APPROVE` 或 `REJECT`，且仅在 `candidatePool=true` 时允许 `CLAIM`/`UNCLAIM`；需要手写签名或存在「必填且可编辑字段」的节点禁止 `selfPolicy=AUTO_APPROVE`、`skipRepeated=true`、`emptyPolicy=AUTO_PASS`，SLA 也禁止 `AUTO_APPROVE`（签名节点禁止 `AUTO_REJECT`）。

### 2.3 选人规则（`OaSelector` + `OaParticipantService.Resolve`）

| `type` | 解析 |
| --- | --- |
| `USER` | 指定账号（1–100 个、去重、必须启用且具备 `oa.task.approve`（抄送为 `oa.cc.view`）授权） |
| `ROLE` / `POSITION` | 指定启用角色 / 岗位下的全部账号 |
| `MANAGER` | 发起人直属主管上溯 `levels`（1–20）级的第 N 级 |
| `MANAGER_CHAIN` | 连续上溯 `levels` 级，或上溯到 `untilRoleId` / `untilPositionId`（二者互斥且与 `levels` 互斥） |
| `ORG_LEADER` | 发起组织的负责人 |
| `SELF_SELECT` | 发起人在发起页手动指定（`OaStartForm.selections`） |
| `FORM_USER` | 引用表单中 `user` / `select` / `integer` 字段的值 |

空人处理：`AUTO_PASS` 直接通过并记录 `AUTO_PASS`；`MANAGER` 交给发起人直属主管；`ADMIN` 交给本租户管理员（`AccountType` 888/999，按 ID 升序）。单节点解析人数上限 500。`selfPolicy=MANAGER` 时若解析结果含发起人则替换为其主管。接收人必须通过 `OaCandidateService` 的授权校验（**不接受只凭账号标识的指派**）。

### 2.4 条件与表决

| 规则 | 实现 |
| --- | --- |
| 条件来源 | `FIELD`（数值比较）、`DICT`（字典选项，仅 `EQ`/`NE` 且选项必须启用）、`ORG` / `POSITION`（发起人组织/岗位快照，仅 `EQ`/`NE`） |
| 条件选择器 | `oa/composables/useOaOptions.ts` 的 `useConditionDictionaries` 以当前会话和语言区分缓存，仅在条件来源为 `DICT` 且具备 `oa.definition.manage` 时查询并过滤缺名类型。`ConditionEditor.vue` 再通过 `conditionOptions` 和会话字典排除没有可用选项的类型。条件来源和运算符来自 `oa_condition_source` 与 `oa_condition_operator`，提交时仍受来源对应的运算符约束 |
| 操作符 | `EQ`、`NE`、`GT`、`GE`、`LT`、`LE`；值长度 ≤256 |
| 分支选择 | `PARALLEL` 使用 `Fork` 并等待全部分支汇合。`CONDITION` 通过 `Switch` 取优先级顺序首个命中项，`INCLUSIVE` 取全部命中项。无匹配时走兜底分支。`OaParticipation.Branches` 保存已选择路径，普通恢复沿原路径继续，不因表单后续修改而重选 |
| 表决 | `OR` 任一同意即通过；`AND`/`SEQ` 全票通过（`SEQ` 逐个激活）；`RATIO` 用整数交叉相乘比较 `votes*100 >= ratio*total`，避免先舍入百分比 |
| 去重 | `skipRepeated=true` 时跳过上一个审批节点中已同意的相同办理人（记录 `AUTO_SKIP`） |
| 发起人自审 | `selfPolicy=AUTO_APPROVE` 时本人票自动通过（记录 `AUTO_APPROVE`） |

## 3. 24 栅格自定义表单

### 3.1 表单结构（`sys_form_schema` + `OaFormService`）

| 项 | 规则 |
| --- | --- |
| 存储 | `sys_form_schema`：`code`、`name`、`schema_json`（草稿）、`published_schema_json`（发布冻结）、`status`、`published_version`；接口 `GET /api/v1/form-schemas`、`GET /api/v1/form-schemas/{id}` 需 `ops.view`。`POST /api/v1/form-schemas`、`PUT /api/v1/form-schemas/{id}`、`DELETE /api/v1/form-schemas/{id}`、`POST /api/v1/form-schemas/{id}/publish` 需 `ops.manage` |
| 字段 | `key`（≤64，`[a-zA-Z_][a-zA-Z0-9_]*`，禁止 `__proto__`/`prototype`/`constructor` 等保留键与 `__v_` 前缀）、`label`、`kind`（`text`/`textarea`/`integer`/`date`/`select`/`switch`/`user`）、`required`、`disabled`、`placeholder`、`help`、`min`/`max`/`precision`（仅 `integer`，`precision` 仅 0）、`multiple`/`clearable`（仅 `select`/`user`）、`options`（仅 `select`，值唯一且为标量）、`span`（**1–24 栅格**） |
| 规模 | 字段数 1–200；表单数据 JSON ≤512,000 字节；文本 ≤32,768 字符 |
| 值校验 | `text`/`textarea` 字符串、`integer` 整数且在 `min`/`max` 内、`date` 严格 `yyyy-MM-dd`、`switch` 布尔、`select` 单选/多选必须命中未禁用选项且不重复、`user` 与 `multiple` 形态一致且 ≤100 个启用账号 |
| 字段权限 | 每个 `START`/`APPROVAL`/`CC` 节点必须给出覆盖全部字段的 `fieldPermissions`（`EDIT`/`READONLY`/`HIDDEN`）；`CC` 与 `disabled` 字段不得 `EDIT`；`HIDDEN` 字段不返回；办理时仅接受本节点 `EDIT` 字段的变更，必填且 `EDIT` 的字段缺失即 `OA_FIELD_INVALID` |
| 监控裁剪 | `OaFormService.MonitorPermissions`：监控人不占用办理节点，任一节点显式 `HIDDEN` 的字段都不通过监控详情披露 |

### 3.2 栅格一致性（`AGENTS.md` 一.6）

[formGrid.ts](../../web/src/components/formGrid.ts) 统一计算 `span` 1–24。`FormBuilderPage.vue` 的设计画布、`DynamicFormDialog.vue` 的预览、`StartDialog.vue` 的发起表单及 `ApprovalDetail.vue` 的详情共用这套规则。后两处复用 [ApprovalFields](../../web/src/modules/oa/components/ApprovalFields.vue)，按节点权限构造 `fieldRule`，由 [SchemaForm](../../web/src/components/SchemaForm.vue) 的 form-create 工厂渲染。手机折单列，缺省宽度只用于排版，不回写定义。

[graphLayout](../../web/src/modules/oa/model/graph.ts) 在 LogicFlow 首次显示前调用 `@logicflow/layout` 的 Dagre。排版时保留分支次序与跨层折点，校验每条边的原始方向，连接节点上下锚点。[FlowCanvas](../../web/src/modules/oa/components/FlowCanvas.vue) 负责显示与交互。画布坐标不参与审批条件判断。

## 4. 运行时流程

**发起申请入口**　 [StartPage.vue](../../web/src/modules/oa/pages/StartPage.vue) 按关键词调用 `GET /api/v1/oa/definitions/available`，用 `collectPaginatedItems` 取齐授权范围内的接口分页，再按启用的 `oa_process_category` 统计和分组。未匹配分类显示「未分类」。页面展示全部匹配卡片，保留上方分类和搜索栏，卡片区占满余高并内部滚动，无底部分页条。

卡片仅显示离线图标、可读流程名和发起操作。名称缺失时显示 `—`，不显示内部编码、主键或技术字段。当 `session.inOriginTenant` 为假（如宿主超管切入企业）或缺少 `definitionId` 时卡片禁用。见[跨页分组与双端布局测试](../../web/tests/oaPages.test.ts)。

```mermaid
sequenceDiagram
  participant U as 发起人
  participant P as OaProcessService
  participant R as OaRuntimeService
  participant E as OaWorkflowService 与 Elsa
  participant D as 当前工作域的 Store
  U->>P: POST /api/v1/oa/instances {definitionId, processVersion, title, data, selections}
  P->>D: 开启事务，锁定定义并检查启用状态与发布版本
  P->>R: 创建实例并调用 Start
  R->>R: 独立单号、组织岗位快照、选人、字段与发起记录
  R->>E: StartWorkflow 按当前发布版构建活动图
  E-->>R: 当前工作流状态、待办批次或子流程书签
  R->>D: Commit 保存实例、任务、记录、抄送、站内消息和回调事件
  P-->>U: 201 + 实例
```

**恢复与并发**

1. `OaWorkflowService.Run` 以 `oa:{tenant}:{id}` 标识实例。预览与实际发起使用相同的图构建和选人逻辑。预览只返回路径，办理才提交业务数据。顺序、条件与并行分支分别由 `Sequence`、`Switch`、`Fork` 推进。
2. `OaCheckpoint` 把 Elsa 工作流状态与组织、岗位、选人、已办理及分支等参与事实关联。状态由序列化器写入 `oa_process_instance.state_json`，表单值单独写入 `data_json`。`RUNNING` 或 `RETURNED` 必须有书签，办结状态不允许残留书签。
3. 再次办理时读取原发布版本，复核租户、实例、定义和版本标识，按 `batch` 或 `child` 匹配书签。管理跳转与定向退回结束旧图并按已完成和豁免状态重入。普通恢复保留其他分支及汇合进度。
4. 实例、任务和业务侧记录受同一工作域事务及版本检查保护。[恢复测试](../../server/tests/LuXiu.Tests/OaWorkflowTests.cs) 覆盖运行器重建、事务回滚、并行分支转交和嵌套预览。

`OaRuntimeService.Start` 用 `YitIdHelper.NextId()` 生成实例主键，另由 [OaSerialNumber.Create](../../server/src/LuXiu.Application/Modules/Oa/Domain/OaSerialNumber.cs) 生成 `OA-yyyyMMdd-XXXXXXXXXXXX`。日期按上海时区取发起日，末段为从 `ABCDEFGHJKLMNPQRSTUVWXYZ23456789` 中独立随机选取的 12 个字符，排除 `I`、`O`、`0`、`1`。唯一索引为 `(TenantId, SerialNo)`。检索、通知摘要、台账和打印字段 `process.serialNo` 使用业务单号，接口的实例 ID 仍用于定位记录。`ApprovalCenterPage.vue` 与 `ApprovalDetail.vue` 通过 `readableOaName` 显示单号，缺失或不可读时显示 `—`。

### 4.1 任务动作（`OaTasksController`）

| 动作 | 接口 | 权限 | 规则 |
| --- | --- | --- | --- |
| 任务详情 | `GET /oa/tasks/{id}` | `oa.task.view` | 按当前任务投影审批单详情 |
| 佐证附件 | `POST /oa/tasks/{id}/evidence` | `oa.task.approve` | `multipart/form-data` 上传，关联当前任务 |
| 同意 | `POST /oa/tasks/{id}/approve` | `oa.task.approve` | 可同时提交本节点可编辑字段、佐证附件、手写签名；委派任务只收集意见不形成最终票；后签完成后回到原任务 |
| 拒绝 | `POST /oa/tasks/{id}/reject` | `oa.task.approve` | 直接办结为 `REJECTED` |
| 退回 | `GET /oa/tasks/{id}/return-nodes` → `POST /oa/tasks/{id}/return` | `oa.task.approve` | 只能退回发起人或本轮已完成的审批节点（同一并行网关的其他分支不算前驱）；退回发起人时按 `resubmitMode` 决定 `RESTART`（清空进度）或 `DIRECT_BACK`（保留已完成节点与网关选择） |
| 转办 | `POST /oa/tasks/{id}/transfer` | `oa.task.transfer` | 重新指派并重置时限 |
| 委派 | `POST /oa/tasks/{id}/delegate` | `oa.task.delegate` | 生成 `DELEGATE` 子任务，原任务 `BLOCKED`，受托人意见返回后 `RESUME` |
| 前加签 / 后加签 / 减签 | `POST /oa/tasks/{id}/add-before`、`POST /oa/tasks/{id}/add-after`、`POST /oa/tasks/{id}/remove-sign` | `oa.task.sign` | 生成 `PRE_SIGN` / `POST_SIGN` 子任务；减签只能移除同批次未办理任务 |
| 抄送 | `POST /oa/tasks/{id}/cc` | `oa.task.cc` | 抄送当前节点可见内容 |
| 签收 / 释放 | `POST /oa/tasks/{id}/claim`、`POST /oa/tasks/{id}/unclaim` | `oa.task.approve` | 候选池（`candidatePool=true`）任务需先签收；签收后同批其他候选人变为 `RESERVED` |
| 批量同意 | `POST /oa/tasks/batch-approve` | `oa.task.approve` | 1–100 条不重复待办；逐项独立提交，需签名或缺必填字段的任务跳过并返回原因码 |
| 我的待办 / 抄送 | `GET /oa/tasks`、`GET /oa/tasks/cc`、`GET /oa/tasks/cc/{id}`、`PUT /oa/tasks/cc/{id}/read` | `oa.task.view` / `oa.cc.view` | 仅 `activated_at` 非空的任务赋予查看权（未轮到即取消的任务无查看权） |

### 4.2 申请单动作（`OaInstancesController`）

| 动作 | 接口 | 权限 |
| --- | --- | --- |
| 发起 | `POST /oa/instances` | `oa.start` |
| 我的申请 / 监控列表 | `GET /oa/instances`（`scope=MINE` 默认，`scope=ALL` 需 `oa.monitor`） | `oa.instance.view` / `oa.monitor` |
| 详情（含只读流程图、轨迹、字段裁剪） | `GET /oa/instances/{id}`（可带 `taskId`/`ccId`/`scope`） | `oa.instance.view` / `oa.start` / `oa.task.view` / `oa.cc.view` / `oa.monitor` |
| 撤回 | `POST /oa/instances/{id}/withdraw` | `oa.instance.withdraw` |
| 催办 | `POST /oa/instances/{id}/remind` | `oa.instance.remind`（间隔 `oa.remind_seconds`，默认 300 秒，超限 429） |
| 退回后重提 | `POST /oa/instances/{id}/resubmit` | `oa.start` |
| 打印快照 | `GET /oa/instances/{id}/print` | `oa.instance.print`（需版本绑定打印模板快照） |
| 佐证下载 | `GET /oa/instances/{id}/evidence/{fileId}` | 与详情同级权限 |
| 评论 | `GET /api/v1/oa/instances/{id}/comments`、`POST /api/v1/oa/instances/{id}/comments` | 与详情同级权限（只能提醒本单有效参与人） |

### 4.3 子流程（`OaRuntimeService.StartChild` 与 `OaBindingService`）

| 规则 | 说明 |
| --- | --- |
| 版本锁定 | 发布时 `OaBindingService.Pin` 把每个 `SUB_PROCESS` 节点锁定到子流程的当前发布版本（写入 `children_json`）；**运行中绝不追随最新草稿** |
| 引用约束 | 子流程必须启用且已发布；禁止循环引用与超过 6 层嵌套；子流程总数 ≤64；子流程不得含 `SELF_SELECT` 节点；`CUSTOM_ROUTE` 父子绑定模式与业务类型必须一致 |
| 字段映射 | `fieldMap` 从子表单键指向父表单键；源字段必须在父表单中可读、类型一致，且子流程发起节点对该字段为 `EDIT`；子流程必填可编辑字段必须全部有映射 |
| 同步 / 异步 | `SYNC` 为子实例创建书签。子流程结束后 `NotifyParent` 仅在父单仍运行且子单 ID 与节点均匹配时唤醒。通过记 `SUB_END`，否则记 `SUB_REJECT` 并拒绝父单。`ASYNC` 启动后父单继续，异步子单无权再次推进父单 |
| 取消 | 父单办结或终止时 `CancelChildren` 把仍在 `RUNNING`/`RETURNED` 的子流程置为 `TERMINATED` |

### 4.4 SLA 与超时（`OaSla` + `OaSlaJob`）

| 规则 | 说明 |
| --- | --- |
| 配置 | `sla{hours(>0, ≤87600, 最多 3 位小数), action: REMIND\|ESCALATE\|AUTO_APPROVE\|AUTO_REJECT, escalateTo: MANAGER\|USER, targetUserId}` |
| 计时 | 任务激活时 `due_at = now + hours`，`timeout_at` 为空表示未处理 |
| 扫描 | Quartz.NET 触发企业任务 `oa_sla`（间隔参数 `oa.sla_scan_ms`，默认 60000ms，范围 1000–3600000）；`OaSlaJob.Run` 按 ID 游标每批 100 条扫描 `PENDING && due_at <= now && timeout_at == null`，逐条独立事务，单条失败不回滚其他 |
| 动作 | `REMIND` 记录 `TIMEOUT` + `REMIND` 并催办；`ESCALATE` 转交指定人或当前办理人上级（不重置时限）；`AUTO_APPROVE` / `AUTO_REJECT` 直接形成表决 |
| 统计 | [OaProcessService.Statistics](../../server/src/LuXiu.Application/Modules/Oa/Services/OaProcessService.cs) 按 `TIMEOUT` 记录聚合节点超时排行 |

### 4.5 离岗代理（`OaDelegateService` + `OaRuntimeService.Receiver`）

- `oa_process_delegate`：`user_id`、`agent_id`、`starts_at`（含）、`ends_at`（不含）、`status`；接口 `GET /api/v1/oa/delegates`、`POST /api/v1/oa/delegates`、`PUT /api/v1/oa/delegates/{id}`、`DELETE /api/v1/oa/delegates/{id}`（`oa.delegate.manage`）。
- **按任务变为待办的时点确定最终接收人**；同一次流转只读取一次生效代理，链式代理会检测循环（`OA_DELEGATE_INVALID`）；同一时段重复设置返回 `OA_DELEGATE_OVERLAP`；代理产生的接收人变化记录 `AUTO_DELEGATE`。

### 4.6 监控干预（`oa.monitor`）

| 动作 | 接口 | 规则 |
| --- | --- | --- |
| 强制转办 | `POST /oa/instances/{id}/force-transfer` | 必须填写原因（≤1000 字），目标为 `PENDING` 任务 |
| 终止 | `POST /oa/instances/{id}/terminate` | 办结为 `TERMINATED` 并取消未完成任务与子流程 |
| 跳转 | `POST /oa/instances/{id}/jump` | 跳到冻结版本的指定节点，跳过的节点记入 `OaParticipation.Waived`（不伪造通过记录）；目标为 `START` 时置 `RETURNED` |
| 统计 | `GET /oa/instances/statistics` | 申请量、通过率（通过 /（通过 + 拒绝））、已办结平均用时、超时排行；时间区间为 UTC 左闭右开 |
| 台账导出 | `GET /oa/instances/export?definitionId=&format=&from=&to=` | xlsx / csv，≤10000 行、≤1000 列，跨版本仅取监控可见字段 |

### 4.7 定义管理（`OaDefinitionsController`）

| 动作 | 接口 | 权限 |
| --- | --- | --- |
| 草稿列表 / 详情 | `GET /oa/definitions`、`GET /oa/definitions/{id}` | `oa.definition.view` |
| 新建 / 更新草稿 | `POST /oa/definitions`、`PUT /oa/definitions/{id}` | `oa.definition.manage`（草稿树 ≤1,000,000 字符） |
| 启停 | `PUT /oa/definitions/{id}/status` | `oa.definition.manage` |
| 发布（冻结版本） | `POST /oa/definitions/{id}/publish` | `oa.definition.publish` |
| 版本历史 / 版本详情 | `GET /oa/definitions/{id}/versions`、`GET /oa/definitions/{id}/versions/{number}` | `oa.definition.view` |
| 删除 | `DELETE /oa/definitions/{id}?version=` | `oa.definition.manage`（仍有 `RUNNING`/`RETURNED` 申请时拒绝 `OA_DEFINITION_IN_USE`） |
| 可发起流程 / 发起页表单 | `GET /oa/definitions/available`、`GET /oa/definitions/{id}/start-form` | `oa.start` |
| 表单字段 | `GET /oa/definitions/forms/{id}/fields` | `oa.definition.manage` |
| 设计资源选项 | `GET /oa/definitions/options?kind=USER\|APPROVER\|CC\|ROLE\|POSITION\|ORG\|PROCESS\|FORM\|PRINT` | `oa.definition.manage` / `oa.start` / `oa.task.view` / `oa.delegate.manage` / `oa.monitor` |
| 条件字典类型 | `GET /api/v1/oa/definitions/dictionary-options` | `oa.definition.manage`。返回当前租户启用的类型，按 `orderNo`、`code` 排序，`value` 为类型编码，`label` 为本地化名称。无需字典管理权限 |
| 路径预览 | `POST /oa/definitions/{id}/preview-route` | `oa.start`（不写入流程、不发消息） |
| JSON 导出 / 导入 / 克隆 | `GET /oa/definitions/{id}/export`、`POST /oa/definitions/import`、`POST /oa/definitions/{id}/clone` | `oa.definition.manage` |
| 回调投递日志 | `GET /oa/definitions/{id}/deliveries` | `oa.definition.manage` / `oa.monitor` |

字典条件要求绑定表单中存在至少一个含可用选项的下拉字段。`flow.ts` 的 `dictionaryField` 按 `kind === 'select'` 和未禁用选项判断。没有符合条件的字段时，`ConditionEditor.vue` 显示 `oa.noDictionaryField`，流程校验也使用同一提示。

`WebhookSettings.vue` 和 `Designer.vue` 按 `oa_hook_event` 展示及校验事件，禁用项不可选。`Deliveries.vue` 按 `oa_delivery_state` 筛选投递状态，事件名称取自 `oa_hook_event`，未识别的事件显示 `—`。

回调按原发布版本读取配置。流转事务保存投递记录与 CAP 消息。处理器按工作域与投递标识加锁，核对已完成尝试次数和终态后发送。业务重试按带抖动的指数延迟重新发布，事件标识保持不变，每次发送重新生成时间戳和签名。接收方应按事件标识去重，详见[回调契约](../foundation/api-and-errors.md)。

导出内容为 `OaDefinitionInput`（**不含回调、实例与工作流状态与书签**）；导入会校验当前租户的分类、表单、打印模板与子流程引用，**必须使用新的流程编码**且不得携带 `webhook` 或 `version`；克隆按新编码复制草稿，不复制回调与发布历史，且仅绑定原定义的打印模板不可自动授权给新定义。

`OaOptionEnums.cs` 提供 [19 组审批枚举](system-config.md)，覆盖流程绑定、节点、选人、条件、审批策略、干预和状态。`ApprovalCenterPage.vue` 按页签读取 `oa_task_state`、`oa_instance_state` 或 `oa_cc_unread`。`Versions.vue`、`Deliveries.vue` 和 `BatchApproval.vue` 使用紧凑表格、弹窗内滚与贴底分页。

## 5. hiprint 打印

| 环节 | 规则 |
| --- | --- |
| 模板 | `sys_print_template` + `sys_print_template_version`（发布快照：`binding_json`、`page_json`、`layout_json`、`published_at`、`published_by_name`）；退役（`retired_at`）后仅保留查看与样例预览 |
| 绑定 | `binding.type` 取 `user`/`org`/`notice`/`file`/`report`（需 `reportId`）或 `oa`（可指定 `definitionId`）；保存与发布都会校验绑定权限 |
| 打印记录选择 | `GET /api/v1/print-templates/{id}/record-options` 对 OA 绑定要求 `print.view` 和 `oa.instance.print`，并由 `OaReadService.Printable` 限定本人发起、已激活的本人任务或本人抄送范围及相应读取权限。`oa.monitor` 不扩展打印范围，指定 `definitionId` 进一步缩小结果 |
| OA 打印 | 流程发布时锁定 `print_template_version_id`（模板必须启用、已发布、未退役，且绑定类型为 `oa`、绑定定义匹配）；`GET /oa/instances/{id}/print` 按查看人权限重新裁剪字段后渲染，输出 `process.*`、`form.*`、`records.*`（含节点名、操作人、动作、意见、时间、手写签名与佐证附件名） |
| 布局安全 | `PrintDocument.Validate` 仅接受静态选项与 10 类元素，限制面板/元素/尺寸/文本长度并拒绝脚本与外链；详见 [接口契约与错误体系](../foundation/api-and-errors.md) |
| 前端 | `reporting/model/hiprint.ts` 在 CSP 受限 iframe 中加载 `vue-plugin-hiprint`（替换其 `eval` 页码模板）、jQuery、JsBarcode、minicolors、bwip-js；`HiprintFrame.vue` 提供设计器（工具箱、属性面板、缩放、纸张）与预览（`@page` 尺寸注入） |

## 6. 常见注意事项与 `AGENTS.md` 红线关联

1. **24 栅格四处一致**（一.6）：设计器画布、预览弹窗、发起弹窗、详情弹窗必须共用 `formGrid.ts`，不得各自实现栅格。
2. **审批流转记录正向时间顺序**（一.6）：`ApprovalProgress.vue` 按 `createdAt` 升序排列，禁止倒序。
3. **禁止裸露雪花 ID 与内部枚举码**（一.7）：节点名、办理人、接收人、动作、状态一律显示名称（`OaReadService.Names`、`StateTag`、`actionLabel`、`SysDict`）；`validId` 仅用于参数校验。
4. **默认按钮常显置灰**（一.5）：批量同意、统计分析等子页签私有按钮放工具栏最右侧并常显；未选任务时 `disabled` 而非隐藏。
5. **子页签紧跟标题**（一.5）：`ApprovalCenterPage.vue` 的 `.page-section-tabs` 位于 `<h1>` 右侧靠左，切换 0px 跳动。
6. **无代码默认值**（二.2）：表单字段默认值只能来自参数或字典默认项；`StartDialog` 不得为下拉自动选第一项。
7. **流程定义不得跨租户复用**：导出 JSON 不含回调与实例，导入必须使用新编码并重新校验引用；子流程版本在发布时锁定，运行中不得追随草稿。
8. **回调安全**：URL 必须为公网 HTTPS，密钥仅写入、修改地址必须重设密钥；事件正文不含表单字段、评论、签名与人员资料。

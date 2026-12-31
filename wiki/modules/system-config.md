---
title: 系统配置与本地化：业务字典（SysDict）、系统参数、行政区划与三端双语文本
module: modules.system-config
scope: fullstack
code_paths:
  - server/src/LuXiu.Core/Modules/Configuration/
  - server/src/LuXiu.Core/SeedData/Dictionaries.cs
  - server/src/LuXiu.Core/SeedData/ParameterSeed.cs
  - server/src/LuXiu.Core/SeedData/InterfaceTexts.json
  - web/src/modules/configuration/
  - web/src/modules/configuration/
  - web/src/modules/configuration/
updated: 2026-12-31
---

# 系统配置与本地化：业务字典（SysDict）、系统参数、行政区划与三端双语文本

字典、系统参数和内置语言包在主库各维护一份全局基线。企业读取基线并叠加自己的改动。区划按整套数据选择来源，字段译文按目标和语言解析。三端内置目录每种语言各 3221 键。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 字典 | `server/src/LuXiu.Core/Modules/Configuration/Api/{DictController,SignedDictController}.cs`、`Services/DictionaryService.cs`、`Domain/DictionaryRules.cs`、`Services/IDictionaryReferences.cs`、`Entity/{DictType,DictItem}.cs`、`SeedData/{Dictionaries,DictionarySeed}.cs` |
| 系统参数 | `server/src/LuXiu.Core/Modules/Configuration/Api/{ParametersController,SignedParametersController,ReminderSettingsController}.cs`、`Services/{ParameterService,ParameterManagementService,RuntimeSettingService,SecretValueService}.cs`、`Dto/ParameterDtos.cs`、`Entity/Parameter.cs`、`SeedData/ParameterSeed.cs` |
| 行政区划 | `server/src/LuXiu.Core/Modules/Configuration/Api/RegionsController.cs`、`Services/{RegionService,RegionSyncService,RegionSyncSchedulerService,AmapDistrictService}.cs`、`Domain/AmapRegionTree.cs`、`Entity/Region.cs` |
| 语种与译文 | `server/src/LuXiu.Core/Modules/Configuration/Api/{LanguagesController,LanguageTextsController,ContentTranslationsController,SignedLanguagesController}.cs`、`Services/{LanguageService,TranslationService,ContentTranslationService,LocalizedErrorService}.cs`、`Domain/TranslationKeys.cs`、`Entity/{Language,LangText,InterfacePack}.cs`、`server/src/LuXiu.Core/SeedData/{LanguageSeed,InterfacePackSeed}.cs` |
| 本地化输出 | `server/src/LuXiu.Core/Localization/{OutputLabels,BuiltInLabels,BuiltInErrorMessageLocalizer,ErrorCatalog}.cs`、`SeedData/InterfaceTexts.json` |
| 前端字典 | `web/src/modules/configuration/pages/TenantDictionaryPage.vue`、`web/src/components/{SysDict,DictTag,DictOptionDialog}.vue`、`web/src/modules/configuration/api/dictionaryStatus.ts`、`web/src/modules/tenancy/composables/sessionStore.ts`（`dicts` 上下文） |
| 前端参数与区划 | `web/src/modules/configuration/pages/{SettingsPage,RegionsPage}.vue`、`web/src/modules/configuration/model/{settings,bundleTerms}.ts`、`web/src/modules/configuration/components/{SettingsOptions,RegionSync,BundlePanel,BundleEditor}.vue`、`web/src/modules/configuration/composables/{useBundleDrafts,useTranslationTargets}.ts`、`web/src/components/RegionCascader.vue` |
| 前端多语言 | `web/src/modules/configuration/*`、`web/scripts/check_locale_keys.mjs` |

## 2. 业务字典（`SysDict`）

### 2.1 模型与内置字典

| 实体 | 关键字段 |
| --- | --- |
| `sys_dict_type` | `code`（同域唯一，也是合并键）、`name`、`sys_flag`（`Y` 标记系统保护和共享）、`is_tenant`、`isEnum`（按类型编码推导的只读接口字段）、`order_no`、`status`、`remark` |
| `sys_dict_data` | 按 `dict_type_id` 与 `value` 合并。保存 `label`、`code`、`tag_type`、`style_setting`、`class_setting`、`is_default`、`order_no`、`status`、`ext_data` 和 `remark`。接口 `ownerScope` 由 `TenantId` 推导，不单独落列 |

`DictionarySeed.Apply` 在主库同步全局内置字典。缺组时建立类型和初始项，已有系统枚举按类型和值补齐缺项，保留可维护项。共享库和独立库企业都直接读取基线，开户无需复制。企业增改可维护选项时仅写本域，目录缓存根据全局与本域修订号失效。

`Dictionaries.Groups` 共 80 组、309 项，其中 68 组枚举含 259 项，12 组非枚举含 50 项。`Dictionaries.Enums` 扫描 Core 和带 `[assembly: DictionarySource]` 的程序集，读取 `[DictEnum]` 和 `[Option]` 的双语标签。

#### 通用业务选项（15 组）

下表来自 `server/src/LuXiu.Core/Enum/BusinessOptionEnums.cs`，各项提供中英文标签且不设默认项。`log_result` 和 `lock_state` 的 `true`、`false` 为字符串。表格顺序不代表默认值。

| 字典 | 值与中文标签 |
| --- | --- |
| `file_visibility` | `SCOPE`（按数据范围）、`ORG`（本组织或所有人）、`PRIVATE`（仅所有人） |
| `notice_audience` | `ALL`（全体成员）、`ORG`（指定组织）、`ROLE`（指定角色）、`USER`（指定成员） |
| `log_source` | `LIVE`（在线日志）、`ARCHIVE`（归档日志）、`ALL`（全部结果） |
| `log_type` | `LOGIN`（登录日志）、`OPERATION`（操作日志）、`RUNTIME`（运行日志） |
| `log_level` | `INFO`（信息）、`WARN`（警告）、`ERROR`（错误） |
| `access_realm` | `SYSTEM`（系统）、`TENANT`（企业） |
| `log_result` | `true`（成功）、`false`（失败） |
| `notice_content_format` | `HTML`（富文本）、`PLAIN`（纯文本） |
| `expiry_channel` | `IN_APP`（站内消息）、`EMAIL`（邮件）、`BOTH`（站内消息和邮件） |
| `open_record_mode` | `SUMMARY`（记录脱敏摘要）、`METADATA`（仅元数据） |
| `oa_delivery_state` | `PENDING`（待投递）、`SENDING`（投递中）、`DELIVERED`（已送达）、`RETRY`（待重试）、`FAILED`（失败） |
| `oa_hook_event` | `START`（发起申请）、`ARRIVE`（待办到达）、`APPROVE`（同意意见）、`REJECT`（拒绝意见）、`RETURN`（退回申请）、`WITHDRAW`（撤回申请）、`TIMEOUT`（任务超时）、`APPROVED`（通过办结）、`REJECTED`（拒绝办结）、`TERMINATED`（终止办结） |
| `lock_state` | `true`（锁定中）、`false`（已解锁） |
| `report_aggregate` | `count`（数量）、`sum`（合计）、`avg`（平均值）、`min`（最小值）、`max`（最大值） |
| `report_sort_direction` | `ASC`（升序）、`DESC`（降序） |

12 组基础枚举字典为 `common_status`、`yes_no`、`gender`、`data_scope`、`notice_status`、`file_state`、`notice_publish_mode`、`receipt_mode`、`tenant_type`、`tenant_status`、`db_type`、`notify_delivery_state`。

12 组非枚举字典为 `currency`、`org_type`、`employee_status`、`employment_type`、`oa_process_category`、`notice_type`、`notice_priority`、`storage_provider`、`notify_channel`、`codegen_control_type`、`codegen_query_type`、`print_mode`。`oa_process_category` 初始无选项，由租户维护。`storage_provider` 包含 `LOCAL`、`OSS`、`MINIO`、`S3`、`TENCENT_COS`。

`NoticeStatusEnum` 和 `FileStateEnum` 分别提供公告状态和文件状态。`NoticesPage.vue` 使用 `SysDict` 读取会话字典 `notice_status`，会话通过 `GET /api/v1/dicts/all` 加载。只需公告状态时可用 `GET /api/v1/dicts/all?codes=notice_status` 单独查询。两组枚举只读，报表筛选也复用其本地化选项。

下列管理、审批和协作枚举均只读且无默认项。`region_sync_scope`、`oa_cc_unread` 使用字符串 `true` / `false`。表单按类型转换，缺默认项时保持空值。`codegen_control_type=Input`、`codegen_query_type=EQ` 是 `DictionarySeed` 显式指定的非枚举默认项。

#### 管理与配置（12 组）

来源为 [`AdministrationOptionEnums.cs`](../../server/src/LuXiu.Core/Enum/AdministrationOptionEnums.cs)。

| 字典编码 | 用途 | 值与中文标签 | 前端使用方 |
| --- | --- | --- | --- |
| `menu_type` | 菜单类型 | `GROUP`（目录）、`ROUTE`（页面）、`BUTTON`（按钮）、`EXTERNAL`（外链）、`REPORT`（报表） | [`RecordEditor.vue`](../../web/src/modules/organization/components/RecordEditor.vue) |
| `menu_open_mode` | 菜单打开方式 | `NEW_WINDOW`（在新标签页打开）、`EMBED`（内嵌显示） | [`RecordEditor.vue`](../../web/src/modules/organization/components/RecordEditor.vue) |
| `dict_tag_type` | 字典标签样式 | `default`（常规）、`primary`（主题）、`success`（成功）、`warning`（警告）、`danger`（危险）、`info`（信息） | [`RecordEditor.vue`](../../web/src/modules/organization/components/RecordEditor.vue) |
| `tenant_expiry_bucket` | 企业到期筛选 | `EXPIRING_7D`（7 天内到期）、`EXPIRING_30D`（30 天内到期）、`EXPIRED`（已过期）、`UPDATED_TODAY`（今日调整到期日） | [`DirectoryPage.vue`](../../web/src/modules/organization/pages/DirectoryPage.vue) |
| `language_direction` | 语言书写方向 | `LTR`（从左到右）、`RTL`（从右到左） | [`settings.ts`](../../web/src/modules/configuration/model/settings.ts) |
| `parameter_value_type` | 参数值类型 | `STRING`（文本）、`NUMBER`（数值）、`BOOLEAN`（布尔值）、`JSON`（JSON 文档） | [`settings.ts`](../../web/src/modules/configuration/model/settings.ts) |
| `auth_provider_type` | 外部认证源类型 | `LDAP`（域账号（LDAP））、`WECOM`（企业微信）、`DINGTALK`（钉钉）、`FEISHU`（飞书）、`OIDC`（开放身份认证（OIDC）） | [`AuthProvidersPage.vue`](../../web/src/modules/configuration/pages/AuthProvidersPage.vue) |
| `translation_target` | 翻译对象 | `SysMenu`（菜单标题）、`SysDictType`（字典类型名称）、`SysDictData`（字典项标签）、`SysErrorCode`（错误提示译文）、`custom`（其他自定义实体） | [`useTranslationTargets.ts`](../../web/src/modules/configuration/composables/useTranslationTargets.ts) |
| `region_level` | 行政区划层级 | `1`（省级）、`2`（市级）、`3`（区县）、`4`（乡镇/街道） | [`RegionsPage.vue`](../../web/src/modules/configuration/pages/RegionsPage.vue) |
| `region_sync_level` | 行政区划同步层级 | `4`（四级 · 省 / 市 / 区县 / 乡镇或街道）、`3`（三级 · 省 / 市 / 区县） | [`RegionSync.vue`](../../web/src/modules/configuration/components/RegionSync.vue) |
| `region_sync_scope` | 行政区划同步范围 | `false`（全国全量）、`true`（指定省份） | [`RegionSync.vue`](../../web/src/modules/configuration/components/RegionSync.vue) |
| `import_mode` | 批量导入模式 | `CREATE_ONLY`（仅新增）、`UPSERT`（新增并更新） | [`ImportCsvDialog.vue`](../../web/src/modules/organization/components/ImportCsvDialog.vue) |

#### OA 审批（19 组）

来源为 [`OaOptionEnums.cs`](../../server/src/LuXiu.Application/Modules/Oa/Enum/OaOptionEnums.cs)。

| 字典编码 | 用途 | 值与中文标签 | 前端使用方 |
| --- | --- | --- | --- |
| `oa_binding_mode` | 审批流程绑定方式 | `FORM_SCHEMA`（动态表单）、`CUSTOM_ROUTE`（站内业务页面） | [`Designer.vue`](../../web/src/modules/oa/components/Designer.vue) |
| `oa_node_type` | 审批节点类型 | `APPROVAL`（审批）、`CC`（抄送）、`CONDITION`（条件分支）、`PARALLEL`（并行分支）、`INCLUSIVE`（包容分支）、`SUB_PROCESS`（子流程） | [`StepEditor.vue`](../../web/src/modules/oa/components/StepEditor.vue) |
| `oa_selector_type` | 审批选人方式 | `USER`（指定人员）、`MANAGER`（第 N 级主管）、`MANAGER_CHAIN`（连续多级主管）、`FORM_USER`（按表单字段选人）、`ROLE`（按角色）、`POSITION`（按岗位）、`ORG_LEADER`（组织负责人）、`SELF_SELECT`（发起人自选） | [`StepSettings.vue`](../../web/src/modules/oa/components/StepSettings.vue) |
| `oa_chain_end` | 主管链终止条件 | `LEVELS`（按层级）、`ROLE`（直至指定角色）、`POSITION`（直至指定岗位） | [`StepSettings.vue`](../../web/src/modules/oa/components/StepSettings.vue) |
| `oa_empty_policy` | 审批人为空时的处理方式 | `MANAGER`（转直属主管）、`ADMIN`（转管理员）、`AUTO_PASS`（自动通过） | [`StepSettings.vue`](../../web/src/modules/oa/components/StepSettings.vue) |
| `oa_approval_mode` | 多人审批方式 | `OR`（或签）、`AND`（会签）、`RATIO`（比例签）、`SEQ`（依次审批） | [`StepSettings.vue`](../../web/src/modules/oa/components/StepSettings.vue) |
| `oa_field_access` | 审批字段权限 | `EDIT`（可编辑）、`READONLY`（只读）、`HIDDEN`（隐藏） | [`StepSettings.vue`](../../web/src/modules/oa/components/StepSettings.vue) |
| `oa_self_policy` | 发起人自审策略 | `AUTO_APPROVE`（本人票自动同意）、`MANAGER`（转直属主管） | [`PolicySettings.vue`](../../web/src/modules/oa/components/PolicySettings.vue) |
| `oa_resubmit_mode` | 审批退回重提方式 | `RESTART`（从头审批）、`DIRECT_BACK`（直达退回节点） | [`PolicySettings.vue`](../../web/src/modules/oa/components/PolicySettings.vue) |
| `oa_timeout_action` | 审批超时动作 | `REMIND`（提醒办理）、`ESCALATE`（升级转办）、`AUTO_APPROVE`（自动同意）、`AUTO_REJECT`（自动拒绝） | [`PolicySettings.vue`](../../web/src/modules/oa/components/PolicySettings.vue) |
| `oa_escalate_to` | 审批超时升级对象 | `MANAGER`（办理人直属主管）、`USER`（指定人员） | [`PolicySettings.vue`](../../web/src/modules/oa/components/PolicySettings.vue) |
| `oa_sub_mode` | 子流程执行方式 | `SYNC`（同步等待）、`ASYNC`（异步执行） | [`SubProcessSettings.vue`](../../web/src/modules/oa/components/SubProcessSettings.vue) |
| `oa_step_action` | 审批节点操作 | `APPROVE`（同意）、`REJECT`（拒绝）、`RETURN`（退回）、`TRANSFER`（转办）、`DELEGATE`（委派）、`ADD_BEFORE`（前加签）、`ADD_AFTER`（后加签）、`REMOVE_SIGN`（减签）、`CC`（抄送）、`CLAIM`（签收）、`UNCLAIM`（反签收） | [`PolicySettings.vue`](../../web/src/modules/oa/components/PolicySettings.vue) |
| `oa_condition_source` | 审批条件来源 | `FIELD`（数值字段）、`DICT`（字典选项）、`ORG`（发起人组织）、`POSITION`（发起人岗位） | [`ConditionEditor.vue`](../../web/src/modules/oa/components/ConditionEditor.vue) |
| `oa_condition_operator` | 审批条件运算符 | `EQ`（等于）、`NE`（不等于）、`GT`（大于）、`GE`（大于等于）、`LT`（小于）、`LE`（小于等于） | [`ConditionEditor.vue`](../../web/src/modules/oa/components/ConditionEditor.vue) |
| `oa_intervention_action` | 审批干预操作 | `force-transfer`（强制转办）、`jump`（跳转节点）、`terminate`（强制终止） | [`Intervention.vue`](../../web/src/modules/oa/components/Intervention.vue) |
| `oa_task_state` | 审批任务状态 | `PENDING`（待办理）、`RESERVED`（他人已签收）、`APPROVED`（已通过）、`REJECTED`（已拒绝）、`RETURNED`（已退回）、`BLOCKED`（等待委派或前加签）、`AFTER`（等待后加签）、`REMOVED`（已减签）、`CANCELLED`（已取消） | [`ApprovalCenterPage.vue`](../../web/src/modules/oa/pages/ApprovalCenterPage.vue) |
| `oa_instance_state` | 审批实例状态 | `RUNNING`（审批中）、`RETURNED`（已退回）、`APPROVED`（已通过）、`REJECTED`（已拒绝）、`WITHDRAWN`（已撤回）、`TERMINATED`（已终止） | [`ApprovalCenterPage.vue`](../../web/src/modules/oa/pages/ApprovalCenterPage.vue) |
| `oa_cc_unread` | 审批抄送阅读状态 | `true`（未读）、`false`（已读） | [`ApprovalCenterPage.vue`](../../web/src/modules/oa/pages/ApprovalCenterPage.vue) |

#### 协作、任务、开发与打印（10 组）

来源为 [`BusinessOptionEnums.cs`](../../server/src/LuXiu.Core/Enum/BusinessOptionEnums.cs)。

| 字典编码 | 用途 | 值与中文标签 | 前端使用方 |
| --- | --- | --- | --- |
| `notify_category` | 通知分类 | `NOTICE`（公告）、`APPROVAL`（审批）、`TENANT_EXPIRY`（到期提醒）、`SECURITY`（安全）、`SYSTEM`（系统） | [`MessagesPage.vue`](../../web/src/modules/collaboration/pages/MessagesPage.vue) |
| `notify_business_type` | 通知业务类型 | `NOTICE_APPROVAL`（公告审批）、`NOTICE_PUBLISH`（公告发布）、`NOTICE_RECEIPT`（公告回执）、`TENANT_EXPIRY`（租户到期）、`SYSTEM_ALERT`（系统提醒）、`OA_APPROVAL`（待我审批）、`OA_CC`（审批抄送）、`OA_RETURN`（审批退回）、`OA_FINISHED`（审批结束）、`OA_REMINDER`（审批催办） | [`MessagesPage.vue`](../../web/src/modules/collaboration/pages/MessagesPage.vue) |
| `task_schedule_mode` | 任务调度方式 | `CRON`（Cron 表达式）、`INTERVAL`（固定间隔） | [`ScheduleEditor.vue`](../../web/src/modules/operations/components/ScheduleEditor.vue) |
| `task_misfire_policy` | 任务错过执行策略 | `DEFAULT`（默认策略（补执行一次））、`FIRE_ONCE`（补执行一次）、`IGNORE`（忽略错过的触发）、`SKIP`（跳过错过的执行） | [`ScheduleEditor.vue`](../../web/src/modules/operations/components/ScheduleEditor.vue) |
| `task_trigger_type` | 任务触发方式 | `SCHEDULED`（定时触发）、`MANUAL`（手动触发）、`MANUAL_RETRY`（手动重试） | [`TaskExecutionHistory.vue`](../../web/src/modules/operations/components/TaskExecutionHistory.vue) |
| `task_result` | 任务执行结果 | `SUCCESS`（执行成功）、`FAILED`（执行失败）、`SKIPPED_LOCKED`（已有任务执行，已跳过） | [`TaskExecutionHistory.vue`](../../web/src/modules/operations/components/TaskExecutionHistory.vue) |
| `codegen_template_category` | 代码生成模板类型 | `CRUD`（单表增删改查）、`TREE`（树形表）、`SUB`（主子表） | [`useCodePreview.ts`](../../web/src/modules/devtools/composables/useCodePreview.ts) |
| `form_field_kind` | 表单字段类型 | `text`（单行文本）、`textarea`（多行文本）、`integer`（整数）、`select`（下拉选择）、`user`（人员选择）、`switch`（开关）、`date`（日期） | [`useFieldKinds.ts`](../../web/src/modules/devtools/composables/useFieldKinds.ts) |
| `print_paper_size` | 打印纸张规格 | `A3`（A3 纸）、`A4`（A4 纸）、`A5`（A5 纸）、`LETTER`（美式信纸） | [`DefinitionPage.vue`](../../web/src/modules/reporting/pages/DefinitionPage.vue)、[`PrintSnapshot.vue`](../../web/src/modules/reporting/components/PrintSnapshot.vue)、[`TemplateDesigner.vue`](../../web/src/modules/reporting/components/TemplateDesigner.vue) |
| `print_orientation` | 打印方向 | `PORTRAIT`（纵向）、`LANDSCAPE`（横向） | [`DefinitionPage.vue`](../../web/src/modules/reporting/pages/DefinitionPage.vue)、[`PrintSnapshot.vue`](../../web/src/modules/reporting/components/PrintSnapshot.vue)、[`TemplateDesigner.vue`](../../web/src/modules/reporting/components/TemplateDesigner.vue) |

### 2.2 规则（`DictionaryRules` + `DictionaryService`）

| 规则 | 说明 |
| --- | --- |
| 系统类型保护 | `sys_flag = Y` 的类型必须保持启用，编码与 `is_tenant` 不可改（`DICT_TYPE_PROTECTED`）。宿主可将本域类型升级为系统类型 |
| 枚举只读 | `isEnum` 的类型与字典项一律不可写（`DICT_ENUM_READ_ONLY`） |
| 归属校验 | 宿主写 `ownerScope = SYSTEM`，企业写 `TENANT`。企业维护须有 `dict.manage`。覆盖继承项时不可改类型或值，关联键保持稳定 |
| 默认项 | 仅启用项可为默认项。保存时清除本域同组其他默认标记，合并时本域默认项优先，全局原值保留 |
| 引用保护 | 修改 `value` 或停用时对 `org_type`、`employee_status`、`employment_type`、`notice_type`、`notice_priority` 执行 `EnsureUnused`：内置选项值直接拒绝（`DICT_ITEM_PROTECTED`）；已被组织/账号/公告引用的值拒绝修改（`DICT_ITEM_IN_USE`），仅「停用已引用项」在参数 `dict.allow_disable_referenced = 1` 时放行 |
| 删除与恢复 | 受保护类型、外域类型和仍含项目的类型不能删除。删除覆盖项等同恢复全局项。删除企业自建项须通过引用检查 |
| 缓存与失效 | `DictionaryService` 的目录缓存区分租户、语言、是否含停用和 `revision.Stamp`（全局与本域修订号）。`Store.Invalidate` 在提交后使相应域缓存失效 |

### 2.3 接口

| 接口 | 权限 |
| --- | --- |
| `GET /api/v1/dicts/all` | 登录后按当前租户和请求语言读取启用的字典与选项，支持 `codes` 限定编码。`useSessionStore()` 返回的 `dicts` 提供会话字典，前端用 `SysDict` 或 `dictionaryChoices` 渲染标签 |
| 标签展示 | `SysDict.vue` 直接显示当前字典项 `label`，去除首尾空白后缺名显示 `—`。见[目录标签测试](../../web/tests/unifiedDirectory.test.ts) |
| 字典页定位 | `TenantDictionaryPage.vue` 先读 `route.query.dictTypeId`，缺省时取 `/dicts/:id/items` 的数字路径参数。选中类型后更新 `dictTypeId`。签名接口中的 `{typeId}` 仍是有效路径参数，见[字典路由测试](../../web/tests/dictionaryTabs.test.ts) |
| `GET /api/v1/dict-types`、`POST /api/v1/dict-types`、`PUT /api/v1/dict-types/{id}`、`DELETE /api/v1/dict-types/{id}`、`GET /api/v1/dict-types/{id}` | `dict.view` / `dict.manage` |
| `GET /api/v1/dict-items`、`POST /api/v1/dict-items`、`PUT /api/v1/dict-items/{id}`、`DELETE /api/v1/dict-items/{id}`、`GET /api/v1/dict-items/{id}` | `dict.view` / `dict.manage` |
| `POST /api/v1/dict-items/{id}/reset` | `dict.manage`，删除本域覆盖并返回恢复后的字典项 |
| `GET /api/v1/open/dict-types`、`GET /api/v1/open/dict-types/{typeId}`、`GET /api/v1/open/dict-types/{typeId}/items`、`GET /api/v1/open/dicts/all` | 开放应用签名。写入和逐端点范围见[签名目录](./open-api-gateway.md) |

## 3. 系统参数（含本地化 `optionLabels`）

### 3.1 模型

`sys_parameter`：`code`（租户内唯一）、`name`、`group_code`、`value_type`（`NUMBER`/`BOOLEAN`/`STRING`/`JSON`）、`default_value`（敏感值加密存储，接口返回 非空 `defaultValue` 掩码 `******`）、`is_tenant_overridable`、`is_secret`、`description`、`built_in`；运行期附加 `builtInValue`、`minValue`、`maxValue`、`allowedValues`、`optionLabels`（**按请求语言解析的选项名称，以 `allowedValues` 原值为键**）、`source`（`BUILT_IN`/`SYSTEM`/`TENANT`）、`hasSecretValue`。

### 3.2 内置参数规模与分组（`ParameterSeed` 实查：数值型 60 + 选项型 42 = 102）

| 分组 | 代表参数 |
| --- | --- |
| `auth` / `security` | `auth.session_idle_minutes`(60)、`auth.session_max_minutes`(720)、`auth.session_limit`(0)、`auth.minimum_score`(3)、`auth.check_score_on_login`、`auth.wait_threshold`(5)、`auth.wait_minutes`(5)、`auth.temporary_minutes`(30)、`auth.credential_delivery`、`auth.logout_mode`(BOTH)、`auth.session_admin`(BOTH)、`auth.session_limit_apply`、`auth.session_time_apply`、`auth.recovery_mode`、`auth.admin_grant_mode`、`auth.dedicated_reset_mode`、`auth.admin_demotion_mode`、`password.minLength`(8)、`login.maxAttempts`(5)、`login.lockMinutes`(15) |
| `captcha` | `captcha.enabled`(1)、`captcha.mode`（`ALTCHA`/`ANIMATED`/`ARITHMETIC`/`TURNSTILE`，内置初值 `ARITHMETIC`）、`captcha.ttl_seconds`(120)、`captcha.issue_window_seconds`(60)、`captcha.issue_limit`(60)、`captcha.site_key`、`captcha.secret`（敏感）、`captcha.verify_url` |
| `mail` | `mail.mode`(CAPTURE/SMTP)、`mail.host`、`mail.port`(587)、`mail.transport`(STARTTLS/SMTPS)、`mail.from`、`mail.username`、`mail.password`（敏感）、`mail.capture_from`、`mail.capture_folder`、`mail.delivery_interval_ms`(2000)、`mail.delivery_batch_size`(20)、`mail.connect_timeout_ms`/`read`/`write`(5000) |
| `file` / `excel` | `file.maxUploadMB`(10)、`file.recycle_days`(30)、`file.allowed_extensions`、`file.blocked_extensions`、`file.preview_media_types`、`file.probe_timeout_ms`(3000)、`excel.import.max_upload_bytes`(5242880)、`excel.import.max_rows`(500) |
| `pagination` / `localization` | `pagination.defaultSize`(20)、`pagination.max_size`(100)、`localization.max_interface_text_length`(2000) |
| `notice` | `notice.publish_mode`(DIRECT/APPROVAL)、`notice.content_format`(HTML/PLAIN)、`notice.receipt_mode`(NONE/AUTO/MANUAL)、`notice.audience_mode`(CURRENT_DEPT/SNAPSHOT)、`notice.audience_children`、`notice.missed_schedule`(AUTO/RECONFIRM)、`notice.attachment_source`(DIRECT/LIBRARY/BOTH)、`notice.batch_size`(100)、`notice.home_count`(5) |
| `oa` | `oa.sla_scan_ms`(60000)、`oa.webhook_retries`(4)、`oa.remind_seconds`(300) |
| `report` / `print` | `report.default_page_size`(20)、`report.max_page_size`(200)、`report.max_source_rows`(10000)、`report.max_export_rows`(5000)、`report.max_dimensions`(8)、`report.query_timeout_ms`(5000)、`print.max_width`(2000)、`print.max_height`(3000)、`print.max_elements`(100)、`print.max_text_length`(2000) |
| `log_archive` | `log_archive.batch_size`(250)、`log_archive.max_run_seconds`(1800)、`log_archive.zone`(Asia/Shanghai) |
| `org` / `dict` / `region` / `tenant` | `org.root_type`(201)、`org.root_sort_no`(0)、`org.dept_disable_members`、`org.dept_disable_children`、`org.transfer_target_scope`、`org.transfer_asset_owner`、`org.merge_asset_owner`、`org.merge_notice_audience`、`dict.allow_disable_referenced`、`region.sync_level`(4)、`region.amap_key`（敏感，租户可覆盖）、`tenant.expiry_reminder_days`(7,1)、`tenant.expiry_reminder_channel`(BOTH) |
| `branding` / `watermark` / `site` / `web` / `notification` | `branding.allow_tenant_select`（种子初值 1，仅保留配置项。当前登录页与登录服务均不读取该项，企业候选由验密结果决定）、`watermark.enabled`/`gap_x`/`gap_y`/`opacity`/`font_size`、`site.title`(LuXiu)、`web.public_origin`、`notification.allowed_webhook_origins` |
| `codegen` | `codegen.in_list`(1)、`codegen.in_form`(1) |

### 3.3 规则与热更新

| 规则 | 实现 |
| --- | --- |
| 类型与范围校验 | `ParameterSeed.Accepts` 按参数逐项校验（数值范围、枚举选项、HTTPS/回环地址、时区、邮箱、扩展名正则、区划 Key 字符集等）；内置参数不可改 `code`/`is_secret`/`value_type`/`is_tenant_overridable`（`PARAMETER_PROTECTED`）；内置参数不可删除 |
| 敏感值 | `captcha.secret`、`mail.password`、`region.amap_key` 用数据保护密钥环按 `{租户}:parameter:{code}` 加密；编辑留空或传 `******` 保留原密文（`SecretValueService.Keep`）；列表、详情、导出均不返回明文 |
| 企业覆盖 | 仅允许修改 `is_tenant_overridable` 的内置参数。企业不得设置非空 `mail.capture_folder`。`isOverridden` 与 `canReset` 用于区分企业覆盖、继承和自建项 |
| 生效值 | `ParameterService.Resolve` 读取目标域合并后的内置非敏感项。缺值或站点标题为空时才取 `ParameterSeed.Initial`，校验失败报 `PARAMETER_INVALID` |
| 缓存 | `RuntimeSettingService` 按目标域及全局、本域修订号读取参数快照，事务内未提交的值不进入共享缓存 |
| 热更新联动 | 保存 `captcha.*` 时校验「启用 + TURNSTILE 必须有 site_key 与 secret」；保存 `mail.delivery_interval_ms`、`oa.sla_scan_ms` 会同步更新对应任务（`mail_delivery`、`oa_sla`）的 Cron 表达式；保存 `log_archive.zone` 会重算任务下次触发时间 |
| `optionLabels` | `ParameterService.Describe` 在 `AllowedValues` 非空时用 `OutputLabels.ParameterOption(code, value)` 生成按请求语言的选项名（优先租户字典译文，其次 `parameters.*` 词条，最后内置中英文），仅用于展示，**不改变存储值**；`AuditSchemaFilter` 将其标记为只读 |

### 3.4 接口

| 接口 | 权限 |
| --- | --- |
| `GET /api/v1/parameters`、`GET /api/v1/parameters/{id}` | `settings.view` / `settings.manage` |
| `POST /api/v1/parameters`、`PUT /api/v1/parameters/{id}`、`DELETE /api/v1/parameters/{id}` | `settings.manage` |
| `POST /api/v1/parameters/{id}/reset` | `settings.manage`，恢复继承值。恢复 `oa.sla_scan_ms` 时仅联动仍沿用原间隔的任务，保留手工改写的调度 |
| `GET /api/v1/expiry-reminders`、`PUT /api/v1/expiry-reminders`、`GET /api/v1/expiry-reminders/deliveries` | `settings.view` / `settings.manage`（投递查询另允许 `system.tenants.view` 或 `system.tenants.manage`）。`ExpiryDelivery.tenantName` 是到期企业的当前名称。`ExpiryReminderService.Deliveries` 先过滤分页，再按当页 `tenantId` 批量查名。该字段只读、不入库，企业已删除时可为空。 |
| `GET /api/v1/site-settings` | 当前租户品牌原值和版本，`settings.view` 或 `settings.manage` |
| `PUT /api/v1/site-settings` | `settings.manage`，按 `version` 保存标题、副标题、徽标、登录背景、水印、备案和版权 |
| `POST /api/v1/site-settings/logo`、`POST /api/v1/site-settings/login-background` | `settings.manage`，以 multipart 上传，返回的图片引用随品牌一起保存 |
| `GET /api/v1/site-settings/logo/{id}`、`GET /api/v1/site-settings/login-background/{id}` | 公开图片，允许匿名读取 |
| `GET /api/v1/open/params` | 签名范围 `tenant.parameter.list`，分页读取参数列表 |
| `PUT /api/v1/open/params/{code}` | 签名范围 `tenant.parameter.update`，按编码提交 `OverrideValue` |

## 4. 行政区划（`sys_region`）

### 4.1 模型与层级

`sys_region`：`parent_id`（0 为顶级）、`code`（租户内唯一）、`name`、`short_name`、`level`（1 省 / 2 地市 / 3 区县 / 4 乡镇街道）、`sort_no`、`status`、`remark`；查询时附加 `hasChildren` 与详情中的 `ancestors` 完整路径。

层级严格按高德返回的 `level` 字段映射（`AmapRegionTree.Insert`）：`province → 1`、`city → 2`、`district → 3`、`street → 4`；**允许跳级**（如东莞市直接下辖街道、省直辖县直接隶属省）；街道编码为 `父编码 + "-s" + 规范化名称 SHA-256 前 10 字节十六进制`（名称变化会产生新编码）。

### 4.2 同步流程

```mermaid
sequenceDiagram
  participant U as 管理员（settings.manage）
  participant RC as RegionsController 与 RegionService
  participant W as RegionSyncSchedulerService
  participant S as RegionSyncService + AmapDistrictService
  participant A as 高德 Web 服务
  U->>RC: POST /api/v1/regions/sync-amap {} 或 {maxLevel, provinceCodes}
  RC->>RC: 层级取 maxLevel ?? 参数 region.sync_level（仅 3 或 4）；校验省码（2 位或 6 位且后四位 0000）
  RC->>RC: 按生效参数所属域解密 region.amap_key
  RC->>W: Start(access, level, provinces, traceId)
  W->>W: 抢分布式锁 regions:amap:{tenantId}，已运行返回 409 REGION_AMAP_BUSY
  W-->>U: 200 + 任务快照（RUNNING）
  W->>S: Quartz 立即调度 SyncJob，独立作用域执行并记录进度
  S->>A: 全国一次，四级模式追加所选二级节点请求。瞬时异常最多重试 3 次
  S->>S: 按当前租户与编码批量写入，保留 ID/启停/备注与源中未返回记录
  W->>W: 写审计 REGION_AMAP_SYNC（状态、层级、省码、增改未变统计、错误码）
  U->>RC: GET /api/v1/regions/sync-amap/status（SUCCEEDED / FAILED / RUNNING / IDLE）
```

| 规则 | 说明 |
| --- | --- |
| 空表与继承 | 新库 `sys_region` 为空。超管同步后，无本地记录的企业读取全局区划。企业同步产生本地记录后，整套查询切到本域，不逐行混合。两处都为空时返回空数组 |
| 恢复 | `POST /api/v1/regions/reset` 需 `settings.manage`，仅企业可清除本域区划并恢复读取全局数据。无单条手工增删改入口 |
| 权限 | 同步与状态查询需 `settings.manage`；列表 `GET /api/v1/regions` 与详情 `GET /api/v1/regions/{id}` 登录即可 |
| 幂等与冲突 | 同域同步持有 `regions:amap:{tenantId}` 租约，重复发起返回 409。`RegionSyncSchedulerService` 通过 `BusinessCache` 保存快照，`SyncJob` 在请求结束后继续执行。查询超过 1 分钟的 `RUNNING` 快照时探查租约，确认执行已中断才改为 `FAILED` |
| 错误码 | `REGION_AMAP_KEY_MISSING`、`REGION_AMAP_LEVEL_INVALID`、`REGION_AMAP_BUSY`、`REGION_AMAP_REJECTED`（502）、`REGION_AMAP_FAILED`（502）、`REGION_CYCLE`（父路径循环） |
| 密钥 | 企业可配置本域 `region.amap_key` 独立同步，`RuntimeSettingService.AmapKey` 按生效参数所属域解密。共用同一密钥时共享上游配额 |

## 5. 语种、词条与字段译文

### 5.1 模型

| 实体 | 说明 |
| --- | --- |
| `sys_lang` | `code`（如 `zh-CN`）、`name`、`iso_code`、`url_code`、`direction`（`LTR`/`RTL`）、日期/时间格式、`week_start`、`grouping`、小数点与千分位、`active`、`is_default`、`built_in`、`published_version` |
| `sys_interface_pack` | `draft`、`published` 分别保存草稿和发布内容，`version` 用于并发控制。全局包保留两套编辑差异，内置语种的企业包只保存增量和发布计数 |
| `sys_lang_text` | 业务字段译文：`entity_name`、`entity_id`、`field_name`、`lang_code`、`content`（上限 `localization.max_interface_text_length`） |

### 5.2 接口与流程

| 接口 | 权限 / 说明 |
| --- | --- |
| `GET /api/v1/languages/active` | 语种与格式偏好。优先使用已登录会话，匿名依次按请求域名、`host`、`tenantCode`、`tenantId` 定位，未指定时使用宿主域。公开发布包采用相同定位规则 |
| `GET /api/v1/languages/{code}/bundle` | 匿名；返回**已发布**词条包（草稿不外泄） |
| `GET /api/v1/languages/{code}/draft`、`PUT /api/v1/languages/{code}/draft`、`POST /api/v1/languages/{code}/publish` | `languages.manage`，按 `version` 校验并发。发布时采用草稿内容并更新发布版本 |
| `GET /api/v1/languages`、`POST /api/v1/languages`、`PUT /api/v1/languages/{id}`、`DELETE /api/v1/languages/{id}`、`GET /api/v1/languages/{id}` | `languages.manage`；编码不可改（`LANGUAGE_PROTECTED`）、至少保留一个启用语种（`LANGUAGE_LAST_ACTIVE`）、被引用不可删（`LANGUAGE_IN_USE`） |
| `GET /api/v1/languages/tenant`、`PUT /api/v1/languages/tenant` | 仅企业域，读需 `settings.view` 或 `settings.manage`，写需 `settings.manage`。空集合继承全局语种 |
| `GET /api/v1/account/language`、`PUT /api/v1/account/language` | 本人语言偏好（下次登录生效） |
| `GET /api/v1/lang-texts`、`POST /api/v1/lang-texts`、`PUT /api/v1/lang-texts/{id}`、`PUT /api/v1/lang-texts/batch` | `languages.manage`；批量写入空白译文即删除对应翻译 |
| `GET /api/v1/lang-texts/menu-options` | `languages.manage`，返回扁平 `{id,parentId,title,sortNo}[]`。宿主超管可见全部菜单，其他场景按 `Access.Grantable` 限定。译文记录的 `targetLabel` 为只读名称，缺名时不显示内部 ID |
| `DELETE /api/v1/lang-texts/{id}` | `languages.manage`，移除本域覆盖后显示全局译文，企业自建译文按软删除处理，不能删除继承项 |
| `GET /api/v1/lang-texts/error-options` | 需 `languages.manage`。`LanguageTextsController.ErrorOptions` 将 `ErrorCatalog.All` 的 242 项按错误码（`StringComparer.Ordinal`）排序，返回 `TranslationErrorOption[]`，`value` 为错误码，`label` 为请求语言对应的英文或中文内置提示。 `configuration/composables/useTranslationTargets.ts` 选择 `SysErrorCode` 时从此接口加载翻译目标 |
| `GET /api/v1/content-translations`、`PUT /api/v1/content-translations` | 业务内容译文（公告、字典项等），按记录复核数据权限 |
| `GET /api/v1/open/languages` | 开放应用签名（`languages.read`） |

### 5.3 运行时解析

- `TranslationService`：按全局与当前域的组合修订号缓存启用语种；`Resolve(preferences, excluded)` 按 `Accept-Language` 权重匹配；`Menus/Types/Items` 为菜单标题、字典类型名与字典项标签批量套用当前语言译文（不同租户同名词条独立保存）；`Error(code, language)` 为错误码提供数据库译文。
- [messageStore](../../web/src/modules/configuration/composables/messageStore.ts) 用 Vue I18n 解析扁平键与命名参数。[activeLanguagesStore](../../web/src/modules/configuration/composables/activeLanguagesStore.ts) 读取可用语种，[localeStore](../../web/src/modules/configuration/composables/localeStore.ts) 读取已发布语言包并按工作域切换资源。新增词条需覆盖服务端资源与本地首屏。
- `LanguageService.Write` 在锁和事务内串行写入，提交后刷新对应域的修订号并清理请求缓存。
- 输出标签：`OutputLabels` 按当前租户与请求语言批量解析参数选项、导出表头、打印字段与枚举标签（优先租户字典译文 → `reports.*`/`status.*`/`common.*` 词条 → 内置 `InterfaceTexts.json`），**不改变查询、筛选与聚合的原值**。

### 5.4 语言包继承、发布与恢复

[InterfacePackSeed](../../server/src/LuXiu.Core/SeedData/InterfacePackSeed.cs) 从 [InterfaceTexts.json](../../server/src/LuXiu.Core/SeedData/InterfaceTexts.json) 生成全局包，并将 `DraftEdits` 和 `PublishedEdits` 分别应用到新基线。草稿单独保留，只有发布内容改变才提升已有包的发布版本。

- 新企业直接读取全局发布包。编辑内置语种时，[InterfaceDelta](../../server/src/LuXiu.Core/Modules/Configuration/Services/LanguageService.cs) 仅保存相对全局发布包的 `{changed, removed}`。前者存改写的键值，后者存主动删除的键。企业生效发布版本为全局发布版本加本域发布次数。
- `LanguageService` 只把请求版本的差异应用到全局发布包。`LanguageBundle.isOverridden` 表示当前版本有差异，`canReset` 表示存在可恢复的企业包，`overriddenKeys` 是草稿与发布两套改写和删除键的有序并集。另一版本只提供键名，草稿值不会出现在公开包中。
- `POST /api/v1/languages/{code}/bundle/reset` 需 `languages.manage`。查询参数 `key` 指定单键，省略则恢复整包，可传 `version` 检查并发。恢复同时移除草稿和发布差异，返回恢复后的草稿包。两侧都无差异时移除本域包。
- `POST /api/v1/languages/{id}/reset` 恢复语种资料，独立于词条包。入口按 `languages.manage` 授权。回归覆盖见[全局基线测试](../../server/tests/LuXiu.Tests/GlobalBaselineTests.cs)与[企业覆盖测试](../../web/tests/tenantOverrides.test.ts)。

### 5.5 三端双语对齐（`AGENTS.md` 三.1）

| 端 | 文件 | 实查键数 |
| --- | --- | --- |
| 前端中文默认 | `web/src/modules/configuration/model/localeTexts.ts` | 3221 |
| 前端英文回退 | `web/src/modules/configuration/model/englishFallbacks.ts` | 3221 |
| 后端种子 | `server/src/LuXiu.Core/SeedData/InterfaceTexts.json` | `zh-CN` 3221 / `en-US` 3221 |

三端键集和对应中英文逐值一致，无重复键或首尾空白。仓库根目录运行 `node web/scripts/check_locale_keys.mjs` 检查引用，另对照 JSON 的两套文本逐值核验。

## 6. 常见注意事项与 `AGENTS.md` 红线关联

1. **禁止写死业务数据**（二.1）：下拉业务选项一律来自 `/api/v1/dicts/all`、参数或业务接口；`oa_process_category` 初始为空，由租户自行维护。
2. **严格无代码默认值**（二.2）：表单默认值只能来自系统参数或字典 `isDefault = true`；`sessionStore.ts` 导出的 `initialStatus` 和 `initialChoice` 在无默认项时返回 `undefined`，禁止自动选第一项。
3. **行政区划规范**（二.4）：无内置旧区划种子；仅只读查询 + 高德同步；Key 存系统参数 `region.amap_key`；层级严格按高德 `level` 映射 1–4 级。
4. **双语零差异**（三.1）：三份目录必须保持 100% 同集一致、零重复、零首尾空白；新增文案需同时更新三处并通过 `check_locale_keys`。
5. **敏感参数不落明文**：`captcha.secret`、`mail.password`、`region.amap_key` 只写不读，接口返回 `******`；文档与日志禁止记录真实值。
6. **参数变更的副作用**：修改 `mail.delivery_interval_ms`、`oa.sla_scan_ms`、`log_archive.zone`、`captcha.*` 会联动任务计划或校验，必须在变更前确认影响。
7. **禁止裸露内部枚举码**（一.7）：字典值与参数选项在界面一律显示 `label` / `optionLabels`，不得直接展示存储值。

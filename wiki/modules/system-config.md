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
  - web/src/modules/settings/
  - web/src/modules/localization/
updated: 2026-12-29
---

# 系统配置与本地化：业务字典（SysDict）、系统参数、行政区划与三端双语文本

**一句话结论**：系统配置模块由「两级字典（类型 + 字典项）+ 102 个内置系统参数（含本地化 `optionLabels`）+ 只读行政区划（高德同步）+ 语种/词条/字段译文」组成，全部按当前租户隔离；前端中英文目录与后端种子逐键逐值一致，每种语言各 3209 键。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 字典 | `server/src/LuXiu.Core/Modules/Configuration/Api/{DictController,SignedDictController}.cs`、`Services/DictionaryService.cs`、`Domain/DictionaryRules.cs`、`Services/IDictionaryReferences.cs`、`Entity/{DictType,DictItem}.cs`、`SeedData/{Dictionaries,DictionarySeed}.cs` |
| 系统参数 | `server/src/LuXiu.Core/Modules/Configuration/Api/{ParametersController,SignedParametersController,ReminderSettingsController}.cs`、`Services/{Parameters,PlatformSettings,SecretValues}.cs`、`Dto/EffectiveParameter.cs`、`Entity/Parameter.cs`、`SeedData/ParameterSeed.cs` |
| 行政区划 | `server/src/LuXiu.Core/Modules/Configuration/Api/RegionsController.cs`、`Services/{RegionSync,RegionSyncWorker,AmapDistrictClient}.cs`、`Domain/AmapRegionTree.cs`、`Entity/Region.cs` |
| 语种与译文 | `server/src/LuXiu.Core/Modules/Configuration/Api/{LanguagesController,LanguageTextsController,ContentTranslationsController,SignedLanguagesController}.cs`、`Services/{LanguageService,Translations,LocalizedErrors,CacheInvalidated}.cs`、`Domain/TranslationKeys.cs`、`Entity/{Language,LangText,InterfacePack}.cs`、`server/src/LuXiu.Core/SeedData/{LanguageSeed,InterfacePackSeed}.cs` |
| 本地化输出 | `server/src/LuXiu.Core/Localization/{OutputLabels,BuiltInLabels,BuiltInErrorMessageLocalizer,ErrorCatalog}.cs`、`SeedData/InterfaceTexts.json` |
| 前端字典 | `web/src/modules/configuration/pages/TenantDictionaryPage.vue`、`web/src/components/{SysDict,DictTag,DictOptionDialog}.vue`、`web/src/modules/directory/dictionaryStatus.ts`、`web/src/modules/identity/stores/sessionStore.ts`（`dicts` 上下文） |
| 前端参数与区划 | `web/src/modules/settings/{SettingsPage,settings,SettingsOptions,RegionsPage,RegionSync,BundlePanel,BundleEditor,useBundleDrafts,bundleTerms,translationTargets}.ts/vue`、`web/src/components/RegionCascader.vue` |
| 前端多语言 | `web/src/modules/localization/*`、`web/scripts/check_locale_keys.mjs` |

## 2. 业务字典（`SysDict`）

### 2.1 模型与内置字典

| 实体 | 关键字段 |
| --- | --- |
| `sys_dict_type` | `code`（租户内唯一）、`name`、`sys_flag`（`Y` 系统保护）、`is_tenant`（`Y`/`N` 租户可用）、`is_enum`（枚举映射，只读）、`order_no`、`status`、`remark` |
| `sys_dict_data` | `dict_type_id`、`label`、`value`（≤128）、`code`（同类型内唯一，可空）、`tag_type`、`style_setting`、`class_setting`、`is_default`、`owner_scope`（`SYSTEM`/`TENANT`）、`order_no`、`status`、`ext_data`（JSON）、`remark` |

启用启动写入且打开 `InitializeSeedData` 时，`Bootstrap` 对平台及所有启用的共享库、独立库企业执行 `DictionarySeed.Apply`。逐一检查 81 组内置字典（含 69 组枚举），缺组时创建类型和初始项。已有组仅为系统枚举按类型和值补缺项，保留可维护字典的增删改。只有新增类型或选项时，才在事务提交后通过 `revision.Invalidate(db.Owner)` 刷新对应数据域的字典缓存版本。

`Dictionaries.Groups` 定义 81 组内置字典，其中 69 组为只读枚举，12 组为非枚举。`Dictionaries.Enums` 扫描 Core 和带 `[assembly: DictionarySource]` 的程序集。`LuXiu.Application/AssemblyMarker.cs` 注册业务程序集，使 OA 选项进入同一目录。`DictType.IsEnum` 和 `DictItem.IsEnum` 按编码计算，枚举项的 `source` 为 `ENUM`。

#### 通用业务选项（15 组）

下表来自 `server/src/LuXiu.Core/Enum/BusinessOptionEnums.cs`，各项提供中英文标签且不设默认项。`log_result` 和 `lock_state` 的 `true`、`false` 为字符串。表格顺序不代表默认值。

| 字典 | 值与中文标签 |
| --- | --- |
| `file_visibility` | `SCOPE`（按数据范围）、`ORG`（本组织或所有人）、`PRIVATE`（仅所有人） |
| `notice_audience` | `ALL`（全体成员）、`ORG`（指定组织）、`ROLE`（指定角色）、`USER`（指定成员） |
| `log_source` | `LIVE`（在线日志）、`ARCHIVE`（归档日志）、`ALL`（全部结果） |
| `log_type` | `LOGIN`（登录日志）、`OPERATION`（操作日志）、`RUNTIME`（运行日志） |
| `log_level` | `INFO`（信息）、`WARN`（警告）、`ERROR`（错误） |
| `access_realm` | `PLATFORM`（平台）、`TENANT`（企业） |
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

#### 业务选项扩充与租户升级

下列三批共新增 42 组、170 个双语选项，均只读且不设默认项。`region_sync_scope`、`oa_cc_unread` 也使用字符串 `true` / `false`。表单按类型转换，缺默认项时保持空值。`DictionarySeed` 显式设置的 `codegen_control_type=Input`、`codegen_query_type=EQ` 属于非枚举字典。

- 平台初始化由 `Bootstrap` 调用 `DictionarySeed.Apply`。新企业开户由 `TenantSnapshot` 复制类型和字典项，并重映射 `DictTypeId`。
- 既有企业按本节开头的启动条件补种。`BusinessOptionTests.cs` 核验平台与两种新开户模式。`DictionaryUpgradeTests.cs` 覆盖原有 22、39、52、71 组的共享库和独立库企业，并验证重复启动时类型 ID、选项 ID 与缓存版本不变。

#### 管理与配置（13 组）

来源为 [`AdministrationOptionEnums.cs`](../../server/src/LuXiu.Core/Enum/AdministrationOptionEnums.cs)。

| 字典编码 | 用途 | 值与中文标签 | 前端使用方 |
| --- | --- | --- | --- |
| `menu_scope` | 菜单适用范围 | `COMMON`（通用）、`PLATFORM`（平台） | [`RecordEditor.vue`](../../web/src/modules/directory/RecordEditor.vue) |
| `menu_type` | 菜单类型 | `GROUP`（目录）、`ROUTE`（页面）、`BUTTON`（按钮）、`EXTERNAL`（外链）、`REPORT`（报表） | [`RecordEditor.vue`](../../web/src/modules/directory/RecordEditor.vue) |
| `menu_open_mode` | 菜单打开方式 | `NEW_WINDOW`（在新标签页打开）、`EMBED`（内嵌显示） | [`RecordEditor.vue`](../../web/src/modules/directory/RecordEditor.vue) |
| `dict_tag_type` | 字典标签样式 | `default`（常规）、`primary`（主题）、`success`（成功）、`warning`（警告）、`danger`（危险）、`info`（信息） | [`RecordEditor.vue`](../../web/src/modules/directory/RecordEditor.vue) |
| `tenant_expiry_bucket` | 企业到期筛选 | `EXPIRING_7D`（7 天内到期）、`EXPIRING_30D`（30 天内到期）、`EXPIRED`（已过期）、`UPDATED_TODAY`（今日调整到期日） | [`DirectoryPage.vue`](../../web/src/modules/directory/DirectoryPage.vue) |
| `language_direction` | 语言书写方向 | `LTR`（从左到右）、`RTL`（从右到左） | [`settings.ts`](../../web/src/modules/settings/settings.ts) |
| `parameter_value_type` | 参数值类型 | `STRING`（文本）、`NUMBER`（数值）、`BOOLEAN`（布尔值）、`JSON`（JSON 文档） | [`settings.ts`](../../web/src/modules/settings/settings.ts) |
| `auth_provider_type` | 外部认证源类型 | `LDAP`（域账号（LDAP））、`WECOM`（企业微信）、`DINGTALK`（钉钉）、`FEISHU`（飞书）、`OIDC`（开放身份认证（OIDC）） | [`AuthProvidersPage.vue`](../../web/src/modules/settings/AuthProvidersPage.vue) |
| `translation_target` | 翻译对象 | `SysMenu`（菜单标题）、`SysDictType`（字典类型名称）、`SysDictData`（字典项标签）、`SysErrorCode`（错误提示译文）、`custom`（其他自定义实体） | [`translationTargets.ts`](../../web/src/modules/settings/translationTargets.ts) |
| `region_level` | 行政区划层级 | `1`（省级）、`2`（市级）、`3`（区县）、`4`（乡镇/街道） | [`RegionsPage.vue`](../../web/src/modules/settings/RegionsPage.vue) |
| `region_sync_level` | 行政区划同步层级 | `4`（四级 · 省 / 市 / 区县 / 乡镇或街道）、`3`（三级 · 省 / 市 / 区县） | [`RegionSync.vue`](../../web/src/modules/settings/RegionSync.vue) |
| `region_sync_scope` | 行政区划同步范围 | `false`（全国全量）、`true`（指定省份） | [`RegionSync.vue`](../../web/src/modules/settings/RegionSync.vue) |
| `import_mode` | 批量导入模式 | `CREATE_ONLY`（仅新增）、`UPSERT`（新增并更新） | [`ImportCsvDialog.vue`](../../web/src/modules/directory/ImportCsvDialog.vue) |

#### OA 审批（19 组）

来源为 [`OaOptionEnums.cs`](../../server/src/LuXiu.Application/Modules/Oa/Enum/OaOptionEnums.cs)。

| 字典编码 | 用途 | 值与中文标签 | 前端使用方 |
| --- | --- | --- | --- |
| `oa_binding_mode` | 审批流程绑定方式 | `FORM_SCHEMA`（动态表单）、`CUSTOM_ROUTE`（站内业务页面） | [`Designer.vue`](../../web/src/modules/oa/Designer.vue) |
| `oa_node_type` | 审批节点类型 | `APPROVAL`（审批）、`CC`（抄送）、`CONDITION`（条件分支）、`PARALLEL`（并行分支）、`INCLUSIVE`（包容分支）、`SUB_PROCESS`（子流程） | [`StepEditor.vue`](../../web/src/modules/oa/StepEditor.vue) |
| `oa_selector_type` | 审批选人方式 | `USER`（指定人员）、`MANAGER`（第 N 级主管）、`MANAGER_CHAIN`（连续多级主管）、`FORM_USER`（按表单字段选人）、`ROLE`（按角色）、`POSITION`（按岗位）、`ORG_LEADER`（组织负责人）、`SELF_SELECT`（发起人自选） | [`StepSettings.vue`](../../web/src/modules/oa/StepSettings.vue) |
| `oa_chain_end` | 主管链终止条件 | `LEVELS`（按层级）、`ROLE`（直至指定角色）、`POSITION`（直至指定岗位） | [`StepSettings.vue`](../../web/src/modules/oa/StepSettings.vue) |
| `oa_empty_policy` | 审批人为空时的处理方式 | `MANAGER`（转直属主管）、`ADMIN`（转管理员）、`AUTO_PASS`（自动通过） | [`StepSettings.vue`](../../web/src/modules/oa/StepSettings.vue) |
| `oa_approval_mode` | 多人审批方式 | `OR`（或签）、`AND`（会签）、`RATIO`（比例签）、`SEQ`（依次审批） | [`StepSettings.vue`](../../web/src/modules/oa/StepSettings.vue) |
| `oa_field_access` | 审批字段权限 | `EDIT`（可编辑）、`READONLY`（只读）、`HIDDEN`（隐藏） | [`StepSettings.vue`](../../web/src/modules/oa/StepSettings.vue) |
| `oa_self_policy` | 发起人自审策略 | `AUTO_APPROVE`（本人票自动同意）、`MANAGER`（转直属主管） | [`PolicySettings.vue`](../../web/src/modules/oa/PolicySettings.vue) |
| `oa_resubmit_mode` | 审批退回重提方式 | `RESTART`（从头审批）、`DIRECT_BACK`（直达退回节点） | [`PolicySettings.vue`](../../web/src/modules/oa/PolicySettings.vue) |
| `oa_timeout_action` | 审批超时动作 | `REMIND`（提醒办理）、`ESCALATE`（升级转办）、`AUTO_APPROVE`（自动同意）、`AUTO_REJECT`（自动拒绝） | [`PolicySettings.vue`](../../web/src/modules/oa/PolicySettings.vue) |
| `oa_escalate_to` | 审批超时升级对象 | `MANAGER`（办理人直属主管）、`USER`（指定人员） | [`PolicySettings.vue`](../../web/src/modules/oa/PolicySettings.vue) |
| `oa_sub_mode` | 子流程执行方式 | `SYNC`（同步等待）、`ASYNC`（异步执行） | [`SubProcessSettings.vue`](../../web/src/modules/oa/SubProcessSettings.vue) |
| `oa_step_action` | 审批节点操作 | `APPROVE`（同意）、`REJECT`（拒绝）、`RETURN`（退回）、`TRANSFER`（转办）、`DELEGATE`（委派）、`ADD_BEFORE`（前加签）、`ADD_AFTER`（后加签）、`REMOVE_SIGN`（减签）、`CC`（抄送）、`CLAIM`（签收）、`UNCLAIM`（反签收） | [`PolicySettings.vue`](../../web/src/modules/oa/PolicySettings.vue) |
| `oa_condition_source` | 审批条件来源 | `FIELD`（数值字段）、`DICT`（字典选项）、`ORG`（发起人组织）、`POSITION`（发起人岗位） | [`ConditionEditor.vue`](../../web/src/modules/oa/ConditionEditor.vue) |
| `oa_condition_operator` | 审批条件运算符 | `EQ`（等于）、`NE`（不等于）、`GT`（大于）、`GE`（大于等于）、`LT`（小于）、`LE`（小于等于） | [`ConditionEditor.vue`](../../web/src/modules/oa/ConditionEditor.vue) |
| `oa_intervention_action` | 审批干预操作 | `force-transfer`（强制转办）、`jump`（跳转节点）、`terminate`（强制终止） | [`Intervention.vue`](../../web/src/modules/oa/Intervention.vue) |
| `oa_task_state` | 审批任务状态 | `PENDING`（待办理）、`RESERVED`（他人已签收）、`APPROVED`（已通过）、`REJECTED`（已拒绝）、`RETURNED`（已退回）、`BLOCKED`（等待委派或前加签）、`AFTER`（等待后加签）、`REMOVED`（已减签）、`CANCELLED`（已取消） | [`ApprovalCenter.vue`](../../web/src/modules/oa/ApprovalCenter.vue) |
| `oa_instance_state` | 审批实例状态 | `RUNNING`（审批中）、`RETURNED`（已退回）、`APPROVED`（已通过）、`REJECTED`（已拒绝）、`WITHDRAWN`（已撤回）、`TERMINATED`（已终止） | [`ApprovalCenter.vue`](../../web/src/modules/oa/ApprovalCenter.vue) |
| `oa_cc_unread` | 审批抄送阅读状态 | `true`（未读）、`false`（已读） | [`ApprovalCenter.vue`](../../web/src/modules/oa/ApprovalCenter.vue) |

#### 协作、任务、开发与打印（10 组）

来源为 [`BusinessOptionEnums.cs`](../../server/src/LuXiu.Core/Enum/BusinessOptionEnums.cs)。

| 字典编码 | 用途 | 值与中文标签 | 前端使用方 |
| --- | --- | --- | --- |
| `notify_category` | 通知分类 | `NOTICE`（公告）、`APPROVAL`（审批）、`TENANT_EXPIRY`（到期提醒）、`SECURITY`（安全）、`SYSTEM`（系统） | [`MessagesPage.vue`](../../web/src/modules/collaboration/MessagesPage.vue) |
| `notify_business_type` | 通知业务类型 | `NOTICE_APPROVAL`（公告审批）、`NOTICE_PUBLISH`（公告发布）、`NOTICE_RECEIPT`（公告回执）、`TENANT_EXPIRY`（租户到期）、`SYSTEM_ALERT`（系统提醒）、`OA_APPROVAL`（待我审批）、`OA_CC`（审批抄送）、`OA_RETURN`（审批退回）、`OA_FINISHED`（审批结束）、`OA_REMINDER`（审批催办） | [`MessagesPage.vue`](../../web/src/modules/collaboration/MessagesPage.vue) |
| `task_schedule_mode` | 任务调度方式 | `CRON`（Cron 表达式）、`INTERVAL`（固定间隔） | [`ScheduleEditor.vue`](../../web/src/modules/operations/ScheduleEditor.vue) |
| `task_misfire_policy` | 任务错过执行策略 | `DEFAULT`（默认策略（补执行一次））、`FIRE_ONCE`（补执行一次）、`IGNORE`（忽略错过的触发）、`SKIP`（跳过错过的执行） | [`ScheduleEditor.vue`](../../web/src/modules/operations/ScheduleEditor.vue) |
| `task_trigger_type` | 任务触发方式 | `SCHEDULED`（定时触发）、`MANUAL`（手动触发）、`MANUAL_RETRY`（手动重试） | [`TaskExecutionHistory.vue`](../../web/src/modules/operations/TaskExecutionHistory.vue) |
| `task_result` | 任务执行结果 | `SUCCESS`（执行成功）、`FAILED`（执行失败）、`SKIPPED_LOCKED`（已有任务执行，已跳过） | [`TaskExecutionHistory.vue`](../../web/src/modules/operations/TaskExecutionHistory.vue) |
| `codegen_template_category` | 代码生成模板类型 | `CRUD`（单表增删改查）、`TREE`（树形表）、`SUB`（主子表） | [`preview.ts`](../../web/src/modules/devtools/preview.ts) |
| `form_field_kind` | 表单字段类型 | `text`（单行文本）、`textarea`（多行文本）、`integer`（整数）、`select`（下拉选择）、`user`（人员选择）、`switch`（开关）、`date`（日期） | [`fieldKinds.ts`](../../web/src/modules/devtools/fieldKinds.ts) |
| `print_paper_size` | 打印纸张规格 | `A3`（A3 纸）、`A4`（A4 纸）、`A5`（A5 纸）、`LETTER`（美式信纸） | [`DefinitionPage.vue`](../../web/src/modules/reporting/DefinitionPage.vue)、[`PrintSnapshot.vue`](../../web/src/modules/reporting/PrintSnapshot.vue)、[`TemplateDesigner.vue`](../../web/src/modules/reporting/TemplateDesigner.vue) |
| `print_orientation` | 打印方向 | `PORTRAIT`（纵向）、`LANDSCAPE`（横向） | [`DefinitionPage.vue`](../../web/src/modules/reporting/DefinitionPage.vue)、[`PrintSnapshot.vue`](../../web/src/modules/reporting/PrintSnapshot.vue)、[`TemplateDesigner.vue`](../../web/src/modules/reporting/TemplateDesigner.vue) |

### 2.2 规则（`DictionaryRules` + `DictionaryService`）

| 规则 | 说明 |
| --- | --- |
| 系统类型保护 | `sys_flag = Y` 的类型必须保持启用，编码与 `is_tenant` 不可改（`DICT_TYPE_PROTECTED`）；平台可将公共类型升级为系统类型，升级后不可降级 |
| 枚举只读 | `is_enum` 的类型与字典项一律不可写（`DICT_ENUM_READ_ONLY`） |
| 归属校验 | 平台只能写 `owner_scope = SYSTEM`，企业只能写 `TENANT`（`DICT_OWNER_INVALID`、`DICT_SYSTEM_FORBIDDEN`、`DICT_TENANT_FORBIDDEN`）；已保存项的 `dict_type_id` 与 `owner_scope` 不可变更（`DICT_OWNER_IMMUTABLE`） |
| 默认项 | `is_default` 仅在 `status = 1` 时生效；同类型内设置新默认项时自动清除其他默认项 |
| 引用保护 | 修改 `value` 或停用时对 `org_type`、`employee_status`、`employment_type`、`notice_type`、`notice_priority` 执行 `EnsureUnused`：内置选项值直接拒绝（`DICT_ITEM_PROTECTED`）；已被组织/账号/公告引用的值拒绝修改（`DICT_ITEM_IN_USE`），仅「停用已引用项」在参数 `dict.allow_disable_referenced = 1` 时放行 |
| 删除 | 系统类型不可删（`DICT_TYPE_PROTECTED`）；仍有字典项的类型不可删（`DICT_TYPE_IN_USE`）；删除时把 `code`/`value` 改写为 `deleted-<id>` 以保留编码占用 |
| 缓存与失效 | 目录按 `(租户, 英文, 是否含停用, 修订号)` 缓存于内存（`Redis:DictionaryCacheSeconds`，默认 60 秒）；写入后发布 `CacheInvalidated` 事件使各节点修订号失效 |

### 2.3 接口

| 接口 | 权限 |
| --- | --- |
| `GET /api/v1/dicts/all` | 登录后按当前租户和请求语言读取启用的字典与选项，支持 `codes` 限定编码。`sessionStore.dicts` 提供会话字典，前端用 `SysDict` 或 `dictionaryChoices` 渲染标签 |
| 标签展示 | `SysDict.vue` 默认使用当前字典项的 `label`，去除首尾空白后缺名显示 `—`。`tenant_type`、`data_scope` 不再按旧文案改写已发布标签，见[目录标签测试](../../web/tests/unifiedDirectory.test.ts) |
| 字典页定位 | `TenantDictionaryPage.vue` 先读 `route.query.dictTypeId`，缺省时取 `/dicts/:id/items` 的数字路径参数。选中类型后更新 `dictTypeId`，不再读取 `typeId` 查询别名。签名接口中的 `{typeId}` 仍是有效路径参数，见[字典路由测试](../../web/tests/dictionaryTabs.test.ts) |
| `GET /api/v1/dict-types`、`POST /api/v1/dict-types`、`PUT /api/v1/dict-types/{id}`、`DELETE /api/v1/dict-types/{id}`、`GET /api/v1/dict-types/{id}` | `dict.view` / `dict.manage`（平台端另含平台身份判断） |
| `GET /api/v1/dict-items`、`POST /api/v1/dict-items`、`PUT /api/v1/dict-items/{id}`、`DELETE /api/v1/dict-items/{id}`、`GET /api/v1/dict-items/{id}` | `dict.view` / `dict.manage` |
| `GET /api/v1/open/dict-types`、`GET /api/v1/open/dict-types/{typeId}`、`GET /api/v1/open/dict-types/{typeId}/items`、`GET /api/v1/open/dicts/all` | 开放应用签名。写入和逐端点范围见[签名目录](./open-api-gateway.md) |

## 3. 系统参数（含本地化 `optionLabels`）

### 3.1 模型

`sys_parameter`：`code`（租户内唯一）、`name`、`group_code`、`value_type`（`NUMBER`/`BOOLEAN`/`STRING`/`JSON`）、`default_value`（敏感值加密存储，接口返回 `defaultValue` 掩码 `******`）、`is_tenant_overridable`、`is_secret`、`description`、`built_in`；运行期附加 `built_in_value`、`min_value`、`max_value`、`allowed_values`、`option_labels`（**按请求语言解析的选项名称，以 `allowed_values` 原值为键**）、`source`（`BUILT_IN`/`PLATFORM`/`TENANT`）、`has_secret_value`。

### 3.2 内置参数规模与分组（`ParameterSeed` 实查：数值型 60 + 选项型 42 = 102）

| 分组 | 代表参数 |
| --- | --- |
| `auth` / `security` | `auth.session_idle_minutes`(60)、`auth.session_max_minutes`(720)、`auth.session_limit`(0)、`auth.minimum_score`(3)、`auth.check_score_on_login`、`auth.wait_threshold`(5)、`auth.wait_minutes`(5)、`auth.temporary_minutes`(30)、`auth.credential_delivery`、`auth.logout_mode`(BOTH)、`auth.session_admin`(BOTH)、`auth.session_limit_apply`、`auth.session_time_apply`、`auth.recovery_mode`、`auth.admin_grant_mode`、`auth.dedicated_reset_mode`、`auth.admin_demotion_mode`、`password.minLength`(8)、`login.maxAttempts`(5)、`login.lockMinutes`(15) |
| `captcha` | `captcha.enabled`(1)、`captcha.mode`（`SLIDE`/`ANIMATED`/`ARITHMETIC`/`TURNSTILE`，内置初值 `ARITHMETIC`）、`captcha.ttl_seconds`(120)、`captcha.issue_window_seconds`(60)、`captcha.issue_limit`(60)、`captcha.site_key`、`captcha.secret`（敏感）、`captcha.verify_url` |
| `mail` | `mail.mode`(CAPTURE/SMTP)、`mail.host`、`mail.port`(587)、`mail.transport`(STARTTLS/SMTPS)、`mail.from`、`mail.username`、`mail.password`（敏感）、`mail.capture_from`、`mail.capture_folder`、`mail.delivery_interval_ms`(2000)、`mail.delivery_batch_size`(20)、`mail.connect_timeout_ms`/`read`/`write`(5000) |
| `file` / `excel` | `file.maxUploadMB`(10)、`file.recycle_days`(30)、`file.allowed_extensions`、`file.blocked_extensions`、`file.preview_media_types`、`file.probe_timeout_ms`(3000)、`excel.import.max_upload_bytes`(5242880)、`excel.import.max_rows`(500) |
| `pagination` / `localization` | `pagination.defaultSize`(20)、`pagination.max_size`(100)、`localization.max_interface_text_length`(2000) |
| `notice` | `notice.publish_mode`(DIRECT/APPROVAL)、`notice.content_format`(HTML/PLAIN)、`notice.receipt_mode`(NONE/AUTO/MANUAL)、`notice.audience_mode`(CURRENT_DEPT/SNAPSHOT)、`notice.audience_children`、`notice.missed_schedule`(AUTO/RECONFIRM)、`notice.attachment_source`(DIRECT/LIBRARY/BOTH)、`notice.batch_size`(100)、`notice.home_count`(5) |
| `oa` | `oa.sla_scan_ms`(60000)、`oa.webhook_retries`(4)、`oa.remind_seconds`(300) |
| `report` / `print` | `report.default_page_size`(20)、`report.max_page_size`(200)、`report.max_source_rows`(10000)、`report.max_export_rows`(5000)、`report.max_dimensions`(8)、`report.query_timeout_ms`(5000)、`print.max_width`(2000)、`print.max_height`(3000)、`print.max_elements`(100)、`print.max_text_length`(2000) |
| `log_archive` | `log_archive.batch_size`(250)、`log_archive.max_run_seconds`(1800)、`log_archive.zone`(Asia/Shanghai) |
| `org` / `dict` / `region` / `tenant` | `org.root_type`(201)、`org.root_sort_no`(0)、`org.dept_disable_members`、`org.dept_disable_children`、`org.transfer_target_scope`、`org.transfer_asset_owner`、`org.merge_asset_owner`、`org.merge_notice_audience`、`dict.allow_disable_referenced`、`region.sync_level`(4)、`region.amap_key`（敏感，租户可覆盖）、`tenant.expiry_reminder_days`(7,1)、`tenant.expiry_reminder_channel`(BOTH) |
| `branding` / `watermark` / `site` / `web` / `notification` | `branding.allow_tenant_select`(1)、`watermark.enabled`/`gap_x`/`gap_y`/`opacity`/`font_size`、`site.title`(LuXiu)、`web.public_origin`、`notification.allowed_webhook_origins` |
| `codegen` | `codegen.in_list`(1)、`codegen.in_form`(1) |

### 3.3 规则与热更新

| 规则 | 实现 |
| --- | --- |
| 类型与范围校验 | `ParameterSeed.Accepts` 按参数逐项校验（数值范围、枚举选项、HTTPS/回环地址、时区、邮箱、扩展名正则、区划 Key 字符集等）；内置参数不可改 `code`/`is_secret`/`value_type`/`is_tenant_overridable`（`PARAMETER_PROTECTED`）；内置参数不可删除 |
| 敏感值 | `captcha.secret`、`mail.password`、`region.amap_key` 用数据保护密钥环按 `{租户}:parameter:{code}` 加密；编辑留空或传 `******` 保留原密文（`SecretValues.Keep`）；列表、详情、导出均不返回明文 |
| 租户覆盖 | `Override(code, value)` 仅允许 `is_tenant_overridable` 的参数（否则 `PARAMETER_OVERRIDE_FORBIDDEN`）；企业不可设置 `mail.capture_folder` |
| 生效值 | `Parameters.Resolve` 读取当前租户记录，缺失或非法时回退内置初值；`print.*` 与 `report.*` 取「租户值与内置上限较小者」；`pagination.defaultSize` 不超过 `pagination.max_size` |
| 缓存 | `PlatformSettings` 按请求/任务轮次读取内置参数快照，跨实例通过主库 `Version` 之和核对修订号；事务内未提交的值不进入共享缓存 |
| 热更新联动 | 保存 `captcha.*` 时校验「启用 + TURNSTILE 必须有 site_key 与 secret」；保存 `mail.delivery_interval_ms`、`oa.sla_scan_ms` 会同步更新对应任务（`mail_delivery`、`oa_sla`）的 Cron 表达式；保存 `log_archive.zone` 会重算任务下次触发时间 |
| `optionLabels` | `Parameters.Describe` 在 `AllowedValues` 非空时用 `OutputLabels.ParameterOption(code, value)` 生成按请求语言的选项名（优先租户字典译文，其次 `parameters.*` 词条，最后内置中英文），仅用于展示，**不改变存储值**；`AuditSchemaFilter` 将其标记为只读 |

### 3.4 接口

| 接口 | 权限 |
| --- | --- |
| `GET /api/v1/parameters`、`GET /api/v1/parameters/{id}` | `settings.view` / `settings.manage` |
| `POST /api/v1/parameters`、`PUT /api/v1/parameters/{id}`、`DELETE /api/v1/parameters/{id}` | `settings.manage` |
| `GET /api/v1/expiry-reminders`、`PUT /api/v1/expiry-reminders`、`GET /api/v1/expiry-reminders/deliveries` | `settings.view` / `settings.manage`（投递查询另允许 `platform.tenants.*`）。`ExpiryDelivery.tenantName` 是到期企业的当前名称。`ExpiryReminders.Deliveries` 先过滤分页，再按当页 `tenantId` 批量查名。该字段只读、不入库，企业已删除时可为空。 |
| `GET /api/v1/site-settings` | 当前租户品牌原值和版本，`settings.view` 或 `settings.manage` |
| `PUT /api/v1/site-settings` | `settings.manage`，按 `version` 保存标题、副标题、徽标、登录背景、水印、备案和版权 |
| `POST /api/v1/site-settings/logo`、`POST /api/v1/site-settings/login-background` | `settings.manage`，以 multipart 上传，返回的图片引用随品牌一起保存 |
| `GET /api/v1/site-settings/logo/{id}`、`GET /api/v1/site-settings/login-background/{id}` | 公开图片，允许匿名读取 |
| `GET /api/v1/open/params` | 签名范围 `tenant.parameter.list`，分页读取参数列表 |
| `PUT /api/v1/open/params/{code}` | 签名范围 `tenant.parameter.update`，按编码提交 `OverrideValue` |

## 4. 行政区划（`sys_region`）

### 4.1 模型与层级

`sys_region`：`parent_id`（0 为顶级）、`code`（租户内唯一）、`name`、`short_name`、`level`（1 省 / 2 地市 / 3 区县 / 4 乡镇街道）、`sort_no`、`status`、`remark`；查询时附加 `has_children` 与详情中的 `ancestors` 完整路径。

层级严格按高德返回的 `level` 字段映射（`AmapRegionTree.Insert`）：`province → 1`、`city → 2`、`district → 3`、`street → 4`；**允许跳级**（如东莞市直接下辖街道、省直辖县直接隶属省）；街道编码为 `父编码 + "-s" + 规范化名称 SHA-256 前 10 字节十六进制`（名称变化会产生新编码）。

### 4.2 同步流程

```mermaid
sequenceDiagram
  participant U as 管理员（settings.manage）
  participant RC as RegionsController
  participant W as RegionSyncWorker
  participant S as RegionSync + AmapDistrictClient
  participant A as 高德 Web 服务
  U->>RC: POST /api/v1/regions/sync-amap {} 或 {maxLevel, provinceCodes}
  RC->>RC: 层级取 maxLevel ?? 参数 region.sync_level（仅 3 或 4）；校验省码（2 位或 6 位且后四位 0000）
  RC->>RC: settings.AmapKey()（企业未配置时用平台密钥，密文按所属租户解密）
  RC->>W: Start(access, level, provinces, traceId)
  W->>W: 抢分布式锁 regions:amap:{tenantId}，已运行返回 409 REGION_AMAP_BUSY
  W-->>U: 200 + 任务快照（RUNNING）
  W->>S: 后台独立作用域执行（并行度 32，按租户隔离）
  S->>A: 全国一次 + 四级模式下所选各二级节点请求（间隔 Amap:IntervalMs=250ms，超时 20s，限流退避重试 3 次）
  S->>S: 按当前租户与编码批量写入，保留 ID/启停/备注与源中未返回记录
  W->>W: 写审计 REGION_AMAP_SYNC（状态、层级、省码、增改未变统计、错误码）
  U->>RC: GET /api/v1/regions/sync-amap/status（SUCCEEDED / FAILED / RUNNING / IDLE）
```

| 规则 | 说明 |
| --- | --- |
| 空表起步 | 新系统与新租户 `sys_region` 为空；开户不复制平台区划，重启不清理已有数据；空表时列表与级联返回空数组 |
| 只读 | 仅提供查询与高德同步，**无手工新增/编辑/删除** |
| 权限 | 同步与状态查询需 `settings.manage`；列表 `GET /api/v1/regions` 与详情 `GET /api/v1/regions/{id}` 登录即可 |
| 幂等与冲突 | 同一租户重复发起返回 409；异常停机后状态查询会探测租约并把超过 1 分钟的 `RUNNING` 修正为 `FAILED` |
| 错误码 | `REGION_AMAP_KEY_MISSING`、`REGION_AMAP_LEVEL_INVALID`、`REGION_AMAP_BUSY`、`REGION_AMAP_REJECTED`（502）、`REGION_AMAP_FAILED`（502）、`REGION_CYCLE`（父路径循环） |
| 配额 | 共用平台密钥的租户共享上游配额 |

## 5. 语种、词条与字段译文

### 5.1 模型

| 实体 | 说明 |
| --- | --- |
| `sys_lang` | `code`（如 `zh-CN`）、`name`、`iso_code`、`url_code`、`direction`（`LTR`/`RTL`）、日期/时间格式、`week_start`、`grouping`、小数点与千分位、`active`、`is_default`、`built_in`、`published_version` |
| `sys_interface_pack` | 同一租户每种语言各有一份 `draft`（草稿）和 `published`（发布包）。`version` 用于并发控制。`seed_snapshot` 记录上次合并的内置基准，只供升级使用 |
| `sys_lang_text` | 业务字段译文：`entity_name`、`entity_id`、`field_name`、`lang_code`、`content`（上限 `localization.max_interface_text_length`） |

### 5.2 接口与流程

| 接口 | 权限 / 说明 |
| --- | --- |
| `GET /api/v1/languages/active` | 匿名；按域名 / `tenantId` / `tenantCode` 定位租户，返回启用语种与格式偏好 |
| `GET /api/v1/languages/{code}/bundle` | 匿名；返回**已发布**词条包（草稿不外泄） |
| `GET /api/v1/languages/{code}/draft`、`PUT /api/v1/languages/{code}/draft`、`POST /api/v1/languages/{code}/publish` | `languages.manage`；发布把草稿复制为已发布并递增 `published_version`；并发以 `version` 控制 |
| `GET /api/v1/languages`、`POST /api/v1/languages`、`PUT /api/v1/languages/{id}`、`DELETE /api/v1/languages/{id}`、`GET /api/v1/languages/{id}` | `languages.manage`；编码不可改（`LANGUAGE_PROTECTED`）、至少保留一个启用语种（`LANGUAGE_LAST_ACTIVE`）、被引用不可删（`LANGUAGE_IN_USE`） |
| `GET /api/v1/languages/tenant`、`PUT /api/v1/languages/tenant` | `settings.view` / `settings.manage`；企业启用语种集合（空表示继承平台） |
| `GET /api/v1/account/language`、`PUT /api/v1/account/language` | 本人语言偏好（下次登录生效） |
| `GET /api/v1/lang-texts`、`POST /api/v1/lang-texts`、`PUT /api/v1/lang-texts/{id}`、`DELETE /api/v1/lang-texts/{id}`、`PUT /api/v1/lang-texts/batch` | `languages.manage`；批量写入空白译文即删除对应翻译 |
| `GET /api/v1/lang-texts/error-options` | 需 `languages.manage`。`LanguageTextsController.ErrorOptions` 将 `ErrorCatalog.All` 的 244 项按错误码（`StringComparer.Ordinal`）排序，返回 `TranslationErrorOption[]`，`value` 为错误码，`label` 为请求语言对应的英文或中文内置提示。 `settings/translationTargets.ts` 选择 `SysErrorCode` 时从此接口加载翻译目标 |
| `GET /api/v1/content-translations`、`PUT /api/v1/content-translations` | 业务内容译文（公告、字典项等），按记录复核数据权限 |
| `GET /api/v1/open/languages` | 开放应用签名（`languages.read`） |

### 5.3 运行时解析

- `Translations`：按共享修订号缓存启用语种；`Resolve(preferences, excluded)` 按 `Accept-Language` 权重匹配；`Menus/Types/Items` 为菜单标题、字典类型名与字典项标签批量套用当前语言译文（不同租户同名词条独立保存）；`Error(code, language)` 为错误码提供数据库译文。
- 管理员维护词条包与字典时共用 `CacheInvalidated` 事件（`LanguageService.Write` 串行化并在事务内发布）。
- 输出标签：`OutputLabels` 按当前租户与请求语言批量解析参数选项、导出表头、打印字段与枚举标签（优先租户字典译文 → `reports.*`/`status.*`/`common.*` 词条 → 内置 `InterfaceTexts.json`），**不改变查询、筛选与聚合的原值**。

### 5.4 内置语言包升级

[迁移计划](../../server/src/LuXiu.Application/Infrastructure/ApplicationSchema.cs) 的 `20261229_002` 先在主库及独立库增加可空快照列。允许补种时，`Bootstrap` 对平台及启用的共享库、独立库企业调用 `LanguageSeed.Apply`。新企业通过 `TenantSnapshot.Create` 复制语种、草稿、发布包和基准快照，并重映射 `LanguageId`。只有内置语种且当前种子包含其编码时，才由 [InterfacePackSeed.Apply](../../server/src/LuXiu.Core/SeedData/InterfacePackSeed.cs) 处理。

| 情况 | 合并规则 |
| --- | --- |
| 缺包或已同步 | 缺包时用 [InterfaceTexts.json](../../server/src/LuXiu.Core/SeedData/InterfaceTexts.json) 初始化草稿、发布包与快照。快照已等于当前种子时直接跳过 |
| 首次升级，没有快照 | `PublishedVersion ≤ 1` 时以原发布包为基准。`PublishedVersion > 1` 时，通过 [InterfacePackUpgrade20261229.json](../../server/src/LuXiu.Core/SeedData/InterfacePackUpgrade20261229.json) 识别旧键和可确认的原文。该文件只参与升级，不提供运行时译文 |
| 三方合并 | 以旧基准、当前副本和新种子为输入，分别处理发布包与草稿。仅更新或移除仍等于旧原文的键，保留管理员改写及主动删除。新增键仅在副本不存在同名项时插入，未发布草稿不进入发布包 |
| 版本与缓存 | 创建包或发布内容改变才递增 `Language.PublishedVersion`。仅草稿变化也会保存包，但不提升发布版本。语言或包内容有变动时，`LanguageSeed` 在事务提交后调用 `revision.Invalidate(db.Owner)` 刷新该租户缓存。只补快照时不改包版本、更新时间或缓存版本，回滚也不失效 |

[升级测试](../../server/tests/LuXiu.Tests/LanguagePackUpgradeTests.cs) 中未定制的旧包每种语言原有 2710 键，本次新增 504 键、退役 5 键、更新 11 条既有译文，升级后为 3209 键。租户保留自定义内容后，实际包大小可以不同。当前种子已退役 `insights.configJson` 和 `insights.columnsJson`，新增 `reports.countHint`（分组计数提示）和 `oa.noDictionaryField`（字典条件缺少可用字段时的提示）。

### 5.5 三端双语对齐（`AGENTS.md` 三.1）

| 端 | 文件 | 实查键数 |
| --- | --- | --- |
| 前端中文默认 | `web/src/modules/localization/localeTexts.ts` | 3209 |
| 前端英文回退 | `web/src/modules/localization/englishFallbacks.ts` | 3209 |
| 后端种子 | `server/src/LuXiu.Core/SeedData/InterfaceTexts.json` | `zh-CN` 3209 / `en-US` 3209 |

逐键比对结论：三者键集 100% 一致、零重复、零首尾空白；存在 3 组仅大小写不同的键（`wave.email`/`wave.EMAIL`、`wave.SCOPE`/`wave.scope`、`space.tenant`/`space.TENANT`），按大小写敏感处理。`web/scripts/check_locale_keys.mjs` 在 `pnpm typecheck` 前置校验重复键、键格式、空白、空文案、中英占位符一致，并扫描 `src` 中所有 `t('key')`/`titleKey`/`groupKey` 是否存在于默认目录。

## 6. 常见注意事项与 `AGENTS.md` 红线关联

1. **禁止写死业务数据**（二.1）：下拉业务选项一律来自 `/api/v1/dicts/all`、参数或业务接口；`oa_process_category` 初始为空，由租户自行维护。
2. **严格无代码默认值**（二.2）：表单默认值只能来自系统参数或字典 `isDefault = true`；`sessionStore.initialStatus` / `initialChoice` 在无默认项时返回 `undefined`，禁止自动选第一项。
3. **行政区划规范**（二.4）：无内置旧区划种子；仅只读查询 + 高德同步；Key 存系统参数 `region.amap_key`；层级严格按高德 `level` 映射 1–4 级。
4. **双语零差异**（三.1）：三份目录必须保持 100% 同集一致、零重复、零首尾空白；新增文案需同时更新三处并通过 `check_locale_keys`。
5. **敏感参数不落明文**：`captcha.secret`、`mail.password`、`region.amap_key` 只写不读，接口返回 `******`；文档与日志禁止记录真实值。
6. **参数变更的副作用**：修改 `mail.delivery_interval_ms`、`oa.sla_scan_ms`、`log_archive.zone`、`captcha.*` 会联动任务计划或校验，必须在变更前确认影响。
7. **禁止裸露内部枚举码**（一.7）：字典值与参数选项在界面一律显示 `label` / `optionLabels`，不得直接展示存储值。
8. **Git 纪律**（三.4）：未经负责人明确指示，禁止 `git commit` / `git push`。

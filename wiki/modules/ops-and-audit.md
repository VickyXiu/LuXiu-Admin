---
title: 运维、审计与通知：定时任务调度与执行日志、审计日志、运行监控、通知公告
module: modules.ops-audit
scope: fullstack
code_paths:
  - server/src/LuXiu.Core/Modules/Operations/
  - server/src/LuXiu.Core/SeedData/ScheduledTaskSeed.cs
  - server/src/LuXiu.Application/Modules/Collaboration/
  - server/src/LuXiu.Web.Entry/Infrastructure/
  - web/src/modules/operations/
  - web/src/modules/collaboration/
updated: 2026-12-31
---

# 运维、审计与通知：定时任务调度与执行日志、审计日志、运行监控、通知公告

Quartz.NET 根据全局任务定义与当前域覆盖建立计划。任务执行日志、运行审计和归档记录可按请求编号联查。监控提供节点、缓存、在线用户、库结构和依赖健康信息。协作域处理公告、回执、通知渠道和模板。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 任务调度 | `server/src/LuXiu.Core/Modules/Operations/Services/{OperationsService,ScheduleSettingService,TaskRegistryService,TaskPlanHostedService,TaskActionService,PlanJob,ManualJob}.cs`、`Domain/TaskSchedule.cs`、`SeedData/ScheduledTaskSeed.cs`、`Entity/{ScheduledTask,ScheduledTaskLog,TaskProgress}.cs`、`Api/OperationsController.cs` |
| 审计 | `server/src/LuXiu.Core/Modules/Operations/Services/{AuditService,AuditChangeService,LogTenantNameService}.cs`、`Entity/AuditLog.cs`、`Api/{AuditController,SignedAuditController,SignedAuditLogsController}.cs`、`server/src/LuXiu.Web.Entry/Infrastructure/ApiGuard.cs` |
| 归档 | `Services/LogArchiveService.cs`、`Entity/{LogArchive,LogArchiveSetting}.cs`、`Api/ArchiveController.cs`、`Domain/ArchivePolicy.cs` |
| 监控 | `Services/{HealthProbeService,DatabaseHealthCheckService,RedisHealthCheckService,OperationsService,OnlineUserService,CacheGroupService,ManagementListService,IInterfaceDocs}.cs`、`Api/{MonitoringController,ExportsController}.cs`、`Entity/InstancePulse.cs`、`server/src/LuXiu.Web.Entry/Infrastructure/{RuntimeLogSpool,StructuredLogging}.cs` |
| 动作码与标签 | `server/src/LuXiu.Core/Localization/{OutputLabels,BuiltInLabels}.cs`；前端 `web/src/modules/operations/model/logPresentation.ts`、`monitorFormat.ts` |
| 公告 | `server/src/LuXiu.Application/Modules/Collaboration/Api/{NoticesController,SignedNoticesController,OpenGatewayController}.cs`、`server/src/LuXiu.Application/Modules/Collaboration/Services/{NoticeService,NoticeAudienceService,NoticePublishJob,NoticeContentService,NoticeDistributionHandler,NoticeFileReferenceService,NoticeDictionaryReferenceService,NoticeOrganizationLinkService}.cs`、`server/src/LuXiu.Application/Modules/Collaboration/Domain/{NoticeFlow,AudienceRules,DeliveryRules}.cs`、`server/src/LuXiu.Application/Modules/Collaboration/Entity/{Notice,NoticeRead,NoticeReceipt}.cs` |
| 通知与站内消息 | `Services/{NotificationService,NotificationRuleService,NotificationTemplateService,NotificationDeliveryJob,NotificationChannelService,InboxChannelService,SmtpEmailChannelService,WebhookChannelService,InboxService,NotificationSeed,NotificationTemplateSeed}.cs`、`Api/{NotificationsController,NotificationRulesController,NotificationTemplatesController,SignedNotificationsController}.cs`、`Entity/{Notification,NotificationRule,NotificationTemplate}.cs` |
| 前端运维 | `web/src/modules/operations/pages/{OperationsPage,EventLogPage,RuntimeOverviewPage,CacheGroupsPage,SchemaBrowserPage,InterfaceDocsPage}.vue`、`web/src/modules/operations/components/{FleetView,CacheKeys,TaskExecutionHistory,ScheduleEditor,ArchiveControls,AuditTrace,LogDetail,ClientDetails,ClientValue,SessionIp}.vue`、`components/{CacheCharts,MonitorStats}.vue`、`taskSchedule.ts` |
| 前端公告与消息 | `web/src/modules/collaboration/pages/{NoticesPage,MessagesPage}.vue`、`web/src/modules/collaboration/components/{NoticeDraft,NoticeDetail,NoticeFiles,NoticeTranslations,ReceiptList,ReceiptSummary,InboxLink,PendingBar,HistoryDialog}.vue`、`collaboration.ts`、`notificationRules.ts`（`web/src/modules/collaboration/pages/NotificationRulesPage.vue`、`NotificationTemplates.vue`） |

## 2. 定时任务调度与执行日志

### 2.1 全局任务定义与企业执行进度

`ScheduledTaskSeed` 初始化 9 个全局任务。[TaskRegistryService](../../server/src/LuXiu.Core/Modules/Operations/Services/TaskRegistryService.cs) 从主库取得宿主与有效企业清单，在各自数据库上下文读取 `TaskProgress.Read`。企业只加载审批、公告、回收站、归档四类任务。宿主另有五类系统任务。`sys_task_progress` 按工作域保存执行进度，定义标识和版本相符才沿用本域下次执行时间。首次继承时不会把宿主的执行历史算作该企业已执行。

| 编码 | 名称 | 默认触发 | 作用域 | 说明 |
| --- | --- | --- | --- | --- |
| `oa_sla` | 审批时限扫描 | `oa.sla_scan_ms`（默认 60000ms） | 每租户互斥 | `OaSlaJob.Run` 扫描到期任务并执行超时策略 |
| `notice_publish` | 公告预约发布扫描 | `Notice:TickMs`（1000ms） | 每租户互斥 | `NoticePublishJob.Run` |
| `file_purge` | 文件回收站清理 | `Files:CleanupIntervalMs`（15000ms） | 每租户互斥 | 清理到期回收站对象 |
| `log_archive` | 日志归档 | 每日 `LogArchiveSetting.RunAt`，初值 `00:00` | 每租户互斥 | 只为启用自动归档的工作域注册周期计划 |
| `tenant_expiry` | 企业到期提醒统计 | `Tenants:TickMs`（60000ms） | 宿主互斥 | `ExpiryReminderService.Run` 按计划扫描到期企业 |
| `log_replay` | 运行日志补写 | `RuntimeLog:RetryMs`（2000ms） | **按实例** | `RuntimeLogSpool.Replay`，允许同节点失败记录单次重试 |
| `notice_presence` | 公告调度心跳 | `TaskSchedule:PresenceMs`（1000ms） | **按实例** | 写入 `sys_instance_pulse` |
| `mail_delivery` | 邮件投递 | `mail.delivery_interval_ms`（2000ms） | 宿主调度 | `NotificationDeliveryJob.Poll` 遍历有效工作域，逐域投递 |
| `api_key_revocation` | 过期开放应用撤销 | `TaskSchedule:KeyTickMs`（15000ms） | 宿主调度 | 遍历有效工作域，清理过期幂等记录并停用过期应用 |

### 2.2 调度规则

[TaskActionService](../../server/src/LuXiu.Core/Modules/Operations/Services/TaskActionService.cs) 通过 Quartz.NET 4.11.0 单包注册内存作业存储与服务执行器。每个宿主的调度器并发上限 32，错过触发阈值 1 秒，停机时通知运行中的作业取消并等待结束。计划由业务库重建，不需要单独维护 Quartz 数据库。启动、配置或企业变动、Redis 恢复连接时对齐计划。一个独立库暂不可访问时保留其原计划，其他工作域继续处理。

```mermaid
flowchart TB
  A["TaskPlanHostedService 启动 / 计划变更 / 恢复连接"] --> B["TaskRegistryService.Reconcile"]
  B --> C["读取生效任务、配置版本、时区和进度"]
  C --> D["复用相同计划，替换变更项，清理过期作业"]
  D --> E["Quartz 触发 PlanJob"]
  E --> F["OperationsService.Fire 复查启用状态、版本和执行时隙"]
  M["手动触发或日志补写重试"] --> N["Quartz 立即执行 ManualJob"]
  N --> L["按工作域、任务和可选节点取得互斥锁"]
  F --> L
  L --> R["复读配置与进度，按业务编码调用执行器"]
  R --> H["更新执行进度、日志和运行审计"]
```

按 `scheduled:{tenantId}` 分组、任务编码作键。宿主基线变化时重新计算所有有效工作域，企业变动只更新本域。`Changed` 刷新本机并通过 Redis 通知其他节点。`log_replay` 与 `notice_presence` 以本节点最近一次非 `SKIPPED_LOCKED` 的执行推算到期点。

| 规则 | 说明 |
| --- | --- |
| 表达式 | [TaskSchedule](../../server/src/LuXiu.Core/Modules/Operations/Domain/TaskSchedule.cs) 使用 Quartz 计算六段 Cron（秒在首位，外部约定 0 或 7 为周日）或毫秒间隔。计划接口允许的间隔为 1000–86400000 毫秒。时区取 `log_archive.zone`，无效计划返回 `TASK_SCHEDULE_INVALID` |
| 错过策略 | `DEFAULT` 采用 Quartz 对触发器类型的默认处理。`FIRE_ONCE` 立即补一次，`IGNORE` 和 `SKIP` 跳过错过的触发点。数据库配置和进度仍在执行前复核 |
| 状态 | `1` 自动运行、`2` 暂停但允许手动执行、`3` 禁用（不可触发） |
| 锁 | 集群任务按 `租户+任务名` 互斥，本机任务（`log_replay`、`notice_presence`）按 `租户+任务名+节点` 互斥；抢锁失败返回 409 并记录 `SKIPPED_LOCKED` |
| 并发保护 | 执行前重新读取任务行，版本变化或状态变化即中止；`log_archive` 额外受 `log_archive.max_run_seconds`（默认 1800 秒）时限 |
| 任务列表 | `GET /api/v1/ops/tasks` 需 `ops.view`。企业仅能看到允许本域调度的业务任务 |
| 手动执行 | `POST /api/v1/ops/tasks/{id}/trigger`（`ops.manage`，触发类型 `MANUAL`）；重试 `POST /api/v1/ops/tasks/{id}/logs/{logId}/retry` 仅允许 `log_replay` 的同节点失败记录（`MANUAL_RETRY`，记录 `retry_of_id` / `retried_by_id`） |
| 在线调整 | `PUT /api/v1/ops/tasks/{id}/status`、`PUT /api/v1/ops/tasks/{id}/schedule` 需 `ops.manage`。仅修改归档任务计划时清空归档策略的 `runAt`，由任务表达式接管 |
| 恢复任务 | `POST /api/v1/ops/tasks/{id}/reset` 需 `ops.manage`。还原企业任务定义。若审批扫描间隔与参数覆盖匹配，同时恢复该参数。恢复归档任务时同时移除归档策略覆盖 |
| 执行历史 | `GET /api/v1/ops/tasks/{id}/logs`（`ops.view`，支持 `source=LIVE`、`ARCHIVE` 或 `ALL`、结果、触发方式、节点、时间区间、关键词）、`GET /api/v1/ops/tasks/{id}/logs/{logId}`、`GET /api/v1/ops/tasks/{id}/logs/{logId}/replay`（联查该次执行的运行日志） |
| 调度与筛选 | [taskSchedule.ts](../../web/src/modules/operations/model/taskSchedule.ts) 通过 cron-parser 校验六段数字表达式，用 cronstrue 提供双语说明。`ScheduleEditor.vue` 读取 `task_schedule_mode`、`task_misfire_policy`。`TaskExecutionHistory.vue` 按 `log_source`、`task_trigger_type`、`task_result` 筛选，执行列表与回放事件各有紧凑表格及独立分页 |
| 审计 | 每次执行写入 `sys_audit_log`（`LogType=RUNTIME`、`Resource=任务编码`、`Action=触发类型`、`StatusCode=200/409/500`） |

## 3. 审计日志

`EventLogPage.vue` 使用 `log_type`、`log_level`、`log_source` 和 `access_realm` 选择日志类型、级别、来源及空间。`TaskExecutionHistory.vue` 与 `AuditTrace.vue` 复用 `log_source`。日志结果和锁定历史分别通过 `booleanOptions` 转换 `log_result`、`lock_state` 的字符串选项。

`AuditTrace.vue` 将关联日志和任务执行分表分页，`LogDetail.vue` 分页展示字段明细。这些弹窗沿用 [PageDialog 与 AdaptiveTable](../foundation/frontend-and-ui.md) 的限高、内部滚动和贴底分页规则。

### 3.1 模型（`sys_audit_log`）

| 字段 | 说明 |
| --- | --- |
| `log_type` | `LOGIN` / `OPERATION` / `RUNTIME`（`AuditService.Category(action, status)`：状态 ≥500 为 `RUNTIME`；动作 `LOGIN`/`LDAPLOGIN`/`OAUTHCALLBACK`/`LOGOUT`/`REFRESH` 为 `LOGIN`；其余为 `OPERATION`） |
| `operator_id` / `operator_account` / `action` / `resource` | 操作者与动作、控制器名 |
| `request_path` / `http_method` / `status_code` / `duration_ms` | 请求与耗时 |
| `ip` / `browser` / `operating_system` / `ip_region` / `is_intranet` | 客户端信息（UAParser 读取最长 512 字符 UA；IP2Region 离线归属地；回环/内网返回 `is_intranet=true`、`ip_region="内网"`） |
| `trace_id` / `instance_id` / `exception_type` | 联查标识、执行实例、异常类型（不含堆栈与原文） |
| `target_tenant_id` / `tenant_id` | 操作目标租户与日志所属租户 |
| `changes_json` | 授权审计的字段变更快照（仅非 GET 且状态 <400 时记录，`AuditChangeService`） |
| `detail` | 附加说明（如 `FULL_IP_EXPORT`、`{}`） |
| 运行期附加 | `tenantName`（联查补齐）、`TargetTenantName`（仅内部导出使用）、`level`（INFO/WARN/ERROR）、`source`（`LIVE`/`ARCHIVE`） |

### 3.2 写入与查询

| 规则 | 实现 |
| --- | --- |
| 写入时机 | `ApiGuard`：非 GET 请求或出现 5xx 时写审计；`RuntimeLogSpool` 在运行日志入库失败时加密暂存，由 `log_replay` 任务按作用域与原事件编号补写 |
| 权限 | 列表与详情需 `audit.view`。企业域限定当前企业，宿主域可查当前存储可见的跨域记录。`tenantId` 筛选同时匹配记录所属域与操作目标。查看完整来源地址与明文导出另需 `audit.ip`，操作留痕 |
| 日志与地址 | `GET /api/v1/audit/logs` 与 `GET /api/v1/audit/logs/{id}` 需 `audit.view`。`POST /api/v1/audit/logs/{id}/ip` 另需 `audit.ip` |
| IP 脱敏 | 默认遮蔽：IPv4 只保留前两段（`a.b.*.*`），其他为 `****`；仅 `audit.ip` 可还原 |
| 筛选 | 日志类别、域（`SYSTEM` / `TENANT`）、来源（`LIVE` / `ARCHIVE` / `ALL`）、成功状态、状态码、请求路径、实例、异常类型、企业、操作账号、动作、`traceId`、关键词、时间区间 |
| 联查 | `GET /api/v1/audit/correlations/{traceId}`：合并在线与归档的审计日志、任务执行记录，以及（需 `openapi.view`）开放调用记录 |
| 详情增强 | `DisplayDetail` 在鉴权后把 `changes_json` 中引用的组织、账号、角色、岗位、菜单、区划、套餐 ID 解析为当前可见名称（不回写历史快照，也不扩展开放接口披露范围） |
| `tenantName` | `LogTenantNameService.Fill` 在鉴权、筛选与分页之后一次性从主库解析日志与任务记录所属租户名称；导出时宿主域可额外解析获准查看的目标租户名称 |
| 动作码双语 | `OutputLabels.Action` 将 `LOGIN`/`LOGOUT`/`CHANGE_TENANT`/`REFRESH`/`CREATE`/`UPDATE`/`DELETE`/`SETSTATUS`/`SAVE`/`EXPORT`/`PUBLISH`/`DETAIL`/`PREVIEW`/`UPLOAD`/`DOWNLOAD`/`LDAPLOGIN`/`OAUTHCALLBACK` 与 `ADD*`/`EDIT*`/`DELETE*` + 实体（用户/组织/角色/岗位）映射为当前语言文案；`LogType` 映射为 `audit.login.title` / `audit.operations.title` / `audit.runtime.title`；前端 `logPresentation.ts` 提供 `actionLabel` 等展示映射 |
| 切换与恢复审计 | `CHANGE_TENANT` 保留原操作人标识、账号与目标企业。`logPresentation.ts` 按控制器及动作组合区分 [12 类恢复默认操作](../foundation/api-and-errors.md) 与重置密码、恢复文件等动作 |
| 审计列表 | [EventLogPage.vue](../../web/src/modules/operations/pages/EventLogPage.vue) 的审计列按联查权限分配宽度。有联查时 IP 归属地和操作列为 128px、90px，无联查时为 140px、78px。归属地允许换行，后续列可表内横向滚动。检查切换到窄屏卡片再回桌面后，固定操作列不遮挡文字 |
| 导出 | `POST /api/v1/audit/logs/export` 需 `audit.view`，完整 IP 需 `audit.ip`。签名端点中企业域提供登录和操作日志导出，系统域仅提供两类列表 |
| 归档 | `LogArchiveSetting`：审计 90 天、运行 30 天、开放调用 90 天、任务 30 天（可配，上限 3650），`auto_archive_enabled` 默认开，`run_at` 默认 `00:00`；`GET /api/v1/audit/archive-settings`、`PUT /api/v1/audit/archive-settings`、`POST /api/v1/audit/archive-settings/run`、`GET /api/v1/audit/archive-settings/limits`、`GET /api/v1/audit/runtime-logs` |
| 归档调度 | 保存策略时 `runAt` 可省略、为 `null` 或空白，保留每日时刻或自定义计划。只有提交不同且有效的 `HH:mm` 才改写归档任务表达式并重算下次运行时间 |
| 恢复归档 | `POST /api/v1/audit/archive-settings/reset` 需 `ops.manage`。`LogArchiveService.Reset` 在同一事务中移除本域策略和已覆盖的归档任务，重新继承全局值 |

## 4. 运行监控

| 能力 | 接口（权限） | 说明 |
| --- | --- | --- |
| 主机概览 | `GET /api/v1/ops/overview`（`ops.view`） | 运行时版本、机器名、启动时间、运行时长、工作集、GC 次数、主库健康、Redis 模式与延迟 |
| 在线用户 | `GET /api/v1/ops/online-users`、`GET /api/v1/ops/online-users/{sid}` 需 `ops.view`。`POST /api/v1/ops/online-users/{sid}/kick` 需 `ops.manage` | [OnlineUserService](../../server/src/LuXiu.Core/Modules/Operations/Services/OnlineUserService.cs) 复核当前工作域、有效期、账号状态和安全标记。强退撤销刷新资格，不能强退当前会话 |
| 查看登录 IP | `POST /api/v1/ops/online-users/{sid}/reveal-ip` 需 `audit.ip`，无请求体 | 只读取本域仍有效的会话，缺失或已失效返回 404。`data.ip` 为登录时的连接地址，未记录时为空串。`ApiGuard` 记 `REVEALIP` 审计 |
| 实例 | `GET /api/v1/ops/instances`、`GET /api/v1/ops/instances/{nodeId}`（`ops.view`） | `sys_instance_pulse` 心跳与实例状态 |
| 结构直达 | `RuntimeOverviewPage.vue` → `/ops-schema`（`ops.view`） | `SchemaBrowserPage.vue` 由运维监控进入，无独立种子菜单 |
| 性能 | `GET /api/v1/ops/performance`（`ops.view`） | SQL 分类统计（实例启动后累计）与最近 50 条慢调用（仅操作类型、耗时、结果、请求编号、时间），复用 `Database:SqlDiagnostics:SlowSqlThreshold` |
| 结构浏览 | `GET /api/v1/operations/schema/tables`（`ops.view`） | [OperationsService.cs](../../server/src/LuXiu.Core/Modules/Operations/Services/OperationsService.cs) 中的 `OperationsService.Tables` 比对当前工作域物理库与对应的实体清单，支持按表名 `keyword` 搜索。宿主、共享库使用主库清单，独立库使用业务清单。显示缺表、缺列、多余列和推断关联，不执行 DDL |
| 缓存 | `GET /api/v1/ops/cache/groups`、`GET /api/v1/ops/cache/summary`、`GET /api/v1/ops/cache/keys`、`GET /api/v1/ops/cache/keys/{id}`（`ops.view`）；`POST /api/v1/ops/cache/clear`、`DELETE /api/v1/ops/cache/keys/{id}`（`ops.manage`） | 缓存数含本节点业务条目与命名空间内 Redis 条目；字典与译文按全局和本企业的组合修订号失效；敏感值脱敏，普通字符串最多预览 4 KiB，集合仅显示类型；会话组只读 |
| 接口文档 | `GET /api/v1/ops/interface-docs`、`GET /api/v1/ops/interface-docs/export`（`ops.view`） | 应用内分组和导出。宿主 `/swagger` 与开发、测试环境 `/scalar` 使用同一份 OpenAPI JSON，入口与此管理页分开 |
| 健康检查 | `GET /health`、`GET /health/live`、`GET /health/ready`（匿名） | ASP.NET Core Health Checks 探测主库与 Redis。`/health/live` 仅报告进程存活，`/health` 返回综合报告，`/health/ready` 依赖异常时返回 503。`HealthProbeService` 通过 HybridCache 合并本机并发探测，不读写分布式缓存。`Operations:Health:ResultCacheMs` 初值 1000，设为 0 时直接探测 |
| 管理导出 | `POST /api/v1/exports/{resource}` | 见 [接口契约与错误体系](../foundation/api-and-errors.md) |

[会话地址组件](../../web/src/modules/operations/components/SessionIp.vue)复用于在线用户详情及员工会话。登录时记录的地址在刷新时保留，列表、详情、员工与部门会话均先返回脱敏值。IPv4 保留前两段，其他非空地址返回 `****`，空地址显示 `—`。即便具备 `audit.ip` 也须主动确认查看。结果仅在当前组件显示，切换记录、身份切换、失权、页面停用或卸载时清除，过期响应不回填。详见[会话测试](../../server/tests/LuXiu.Tests/SessionTests.cs)。

[结构浏览](../../web/src/modules/operations/pages/SchemaBrowserPage.vue)通过 `FacetNavigation` 显示可检索的表清单，窄屏使用选择弹窗。技术树支持名称、中文注释、全拼和首字母本地匹配。结构树检索列说明，[接口文档](../../web/src/modules/operations/pages/InterfaceDocsPage.vue)分组同时检索摘要。原始表名和接口路径不改写。列详情在前端分页，物理列注释为空时使用实体说明。说明可换行，推断关联不代表数据库外键。

请求路径在桌面表格允许省略显示，窄屏关闭省略。[CodeSegments](../../web/src/components/CodeSegments.vue) 按斜杠切分，优先在路径段之间换行，单段过长时允许段内折行。复制文本不带附加空格或换行，见[接口路径用例](../../web/tests/operationsAndTools.test.ts)。

## 5. 通知、站内消息与公告

### 5.1 站内消息与通知规则

| 能力 | 规则 |
| --- | --- |
| 消息 | `sys_notification`：接收人、业务类型与版本、标题、摘要、渠道、投递状态、是否业务办结、跳转路径、阅读时间、办结时间、下次投递/催办时间、催办日期与次数、是否需人工关注、最近投递结果；投递状态为 `PENDING`/`SENT`/`ATTENTION`/`READ`/`CLOSED` 五态（`DeliveryRules.Known` + `CanMove` 约束迁移，读消息不结束业务、业务关闭后不可回退）；分类由 `NotificationService.Category(businessType)` 归入 `NOTICE` / `APPROVAL` / `TENANT_EXPIRY` / `SECURITY` / `SYSTEM`；跳转路径经 `DeliveryRules.Safe`/`Target` 白名单归一（仅站内路径与数字详情编号）；个人可标记已读，**不能删除** |
| 接口 | `GET /api/v1/notifications`、`GET /api/v1/notifications/unread-count`、`POST /api/v1/notifications/{id}/read`、`POST /api/v1/notifications/read-all`；开放接口 `GET /api/v1/open/messages`（`messages.read`） |
| 消息筛选 | `MessagesPage.vue` 通过 `SysDict` 读取 `notify_category` 和 `notify_business_type`，按分类和业务类型过滤 |
| 规则列表 | `GET /api/v1/notification-rules`（`settings.view` 或 `settings.manage`）返回 `NotificationRuleView[]`。正常初始化后按业务顺序返回 5 条生效规则，含 `version`、`isOverridden`、`canReset` 和当前域的回调状态 |
| 恢复规则 | `POST /api/v1/notification-rules/{businessType}/reset` 需 `settings.manage`，无请求体。移除本企业该业务类型的覆盖并返回 `NotificationRuleView`，保留其他规则、模板及其他企业的设置 |
| 模板 | `GET /api/v1/notification-templates` 按业务、渠道、语言查询，`POST /api/v1/notification-templates/preview` 只渲染不投递，二者允许 `settings.view` 或 `settings.manage`。`PUT /api/v1/notification-templates` 保存覆写，需 `settings.manage` |
| 恢复模板 | `POST /api/v1/notification-templates/{id}/reset` 需 `settings.manage`，恢复当前业务类型、渠道、语言组合对应的全局模板。投递规则不随模板重置 |
| 投递 | Quartz 触发 `mail_delivery`，宿主适配器调用 `NotificationDeliveryJob.Poll`，按租户互斥处理到期记录；`NotificationChannelService` 路由到 `InboxChannelService`、`SmtpEmailChannelService`、`WebhookChannelService`；未配置的外部渠道返回 `ATTENTION` 且不回显底层异常；静默时段暂缓，业务办结时关闭各渠道记录；外部接收方应允许重复投递 |
| 邮件 | `mail.mode` 默认 `CAPTURE`（写入 `mail.capture_folder`，留空用 `Storage:Directory` 下的 `mail`）；切换 `SMTP` 前需配置 `mail.host`/`from`/`port`/`transport` 及账号口令；连接/读/写分别限时 5000ms；`mail.delivery_interval_ms` 变更会同步任务间隔 |
| 回调 | 见 [接口契约与错误体系](../foundation/api-and-errors.md) 的回调章节（`notification.allowed_webhook_origins` 白名单、不跟随重定向） |
| 实时 | 投递成功后通过 `IRealtime` 推送 `notificationChanged`（未读数）与 `pendingChanged`（待办） |

#### 配置和试投递

[NotificationSeed.cs](../../server/src/LuXiu.Application/Modules/Collaboration/Services/NotificationSeed.cs) 声明两类单表种子。`NotificationSeed.HasData` 按 `NotificationPolicy.Types` 为 `NOTICE_APPROVAL`、`NOTICE_PUBLISH`、`NOTICE_RECEIPT`、`TENANT_EXPIRY`、`SYSTEM_ALERT` 各建立一条规则。`NotificationTemplateSeed.HasData` 为以上类型各提供站内、邮件两种渠道的中英文模板，共 20 份。两类种子只在主库补齐缺失主键，企业开户不写副本。

- **初始值**  [NotificationRuleService.Initial](../../server/src/LuXiu.Application/Modules/Collaboration/Services/NotificationRuleService.cs) 读取 `Notifications:InitialRule`。未覆盖初始化参数时，启用规则及站内渠道，仅到期提醒启用邮件。时区为 `Asia/Shanghai`，时段为 0 至 24 时，关闭催办与回调，催办间隔 60 分钟、每日上限 3 次。初始化设置只用于建种。正常读取走 `Store.Effective`，不在请求时合成缺失规则。
- **企业隔离**  [NotificationRule.ClearHostOnlyFields](../../server/src/LuXiu.Application/Modules/Collaboration/Entity/NotificationRule.cs) 在企业继承时同时清除回调密文和启用标志。因此继承或恢复后的 `webhookEnabled=false`、`hasWebhookUrl=false`、`webhookUrl=null`。企业若需回调，须在本域单独配置。保存按工作域和业务类型隔离密文用途，试投递和正式投递均不使用宿主地址。
- **保存与恢复**  已覆盖的企业保持本域版本，未覆盖企业跟随最新全局值。保存和恢复按工作域与业务类型互斥。宿主或没有对应覆盖的企业执行恢复返回 403，未知类型返回 400。页面恢复成功后使用响应重建编辑草稿并重新加载列表。
- **试投递**  `POST /api/v1/notification-rules/{businessType}/test` 需 `settings.manage`，按当前账号和当前域的生效渠道执行，不修改业务待办。禁用或静默时段分别返回 `DISABLED`、`QUIET_HOURS`。只有指定的有效类型确实缺失生效记录时才返回 404，企业未建覆盖仍可使用基线试投递。

`PUT /api/v1/notification-rules/{businessType}` 需 `settings.manage`。`RuleInput` 和 `NotificationPolicy.Validate` 要求以下 10 项全部显式提交，即使关闭催办也要填写间隔与上限。

| 字段 | 校验 |
| --- | --- |
| `enabled`、`inboxEnabled`、`emailEnabled`、`webhookEnabled`、`reminderEnabled` | 五个布尔值均需提交，站内、邮件、回调至少开启一种 |
| `workdayStartHour`、`workdayEndHour` | 0 ≤ 开始 < 结束 ≤ 24 |
| `timeZoneId` | 有效时区，非空且不超过 64 字符 |
| `reminderIntervalMinutes`、`dailyReminderLimit` | 间隔 30–1440 分钟，每日 1–10 次 |

另将查询返回的 `version` 原样提交，版本不符返回 409。省略 `webhookUrl` 或发送 `******` 保留已存地址。显式 `null`、空串或纯空白表示清除，须同时关闭回调渠道。启用回调必须有有效地址。地址加密保存，已有地址仅返回掩码。`ExpiryReminderService.Run` 只有在队列实际接收提醒后才写 `QueuedAt`，无规则、已禁用、没有接收人或可用渠道均不计入队成功。

[NotificationRulesPage.vue](../../web/src/modules/collaboration/pages/NotificationRulesPage.vue) 在编辑时从生效行构建表单，`notificationRules.ts` 使用 `url` 控件。`SchemaForm.vue` 设置 `autocomplete="off"` 并用 `-webkit-text-security: disc` 遮罩输入，减少浏览器误填。已有地址时，`NotificationRulesPage.vue` 始终显示清除选项，只有明确关闭回调、未填新地址且未忙碌时才能勾选。选中后禁用回调开关与地址输入，提交 `webhookUrl: null`。

### 5.2 公告

`NoticeDraft.vue` 通过 `notice_audience` 选择受众。`SettingsOptions.vue` 通过 `notice_content_format`、`expiry_channel` 分别选择公告正文格式和到期提醒渠道。

| 规则 | 说明 |
| --- | --- |
| 权限 | `notice.view` + 具体动作：`notice.create`、`notice.edit`、`notice.approve`、`notice.publish`、`notice.withdraw`、`notice.receipts.view` |
| 状态流转 | `NoticeFlow`：`DRAFT` →（`APPROVAL` 模式）`APPROVED` → `SCHEDULED` → `PUBLISHED` → `WITHDRAWN`；`DIRECT` 模式可由草稿直接发布/预约；预约无法兑现时转 `RECONFIRM`；实质性改稿（`Revise`）递增 `content_version`、回到 `DRAFT` 并撤销原审批与预约 |
| 可执行动作 | `NoticeFlow.Actions` 按权限 + 状态 + 受众资格计算：`edit`、`delete`、`approve`、`publish`、`schedule`、`cancelSchedule`、`withdraw`、`confirmReceipt`、`viewReceipts` |
| 版本校验 | `NoticeFlow.Ensure`：记录 `version` 必填；审批与发布必须携带匹配的 `contentVersion`（`NOTICE_CONTENT_CONFLICT`） |
| 受众 | `NoticeAudienceService`：`Options`（可选组织/岗位/角色/用户）、`Validate`（按类型校验）、`Handlers`（具备指定权限的处理人）、`Recipients` / `Current`（实时归属或快照）、`Reader`（阅读判定）、`Preview`（发布预演）；参数 `notice.audience_mode`（`CURRENT_DEPT`/`SNAPSHOT`）、`notice.audience_children`（是否展开下级部门） |
| 回执 | `notice.receipt_mode`：`NONE`/`AUTO`（打开即回执）/`MANUAL`（主动确认）；指定人员时按有效人员去重固定分母（`ExpectedReceiptCount`）；动态受众不提供固定分母；回执待办指向 `/messages?category=NOTICE`。`ReceiptList.vue` 在汇总下以紧凑表格显示人员、组织与回执时间，分页贴底 |
| 正文 | `notice.content_format`：`PLAIN`/`HTML`；正文与译文最多 100 万 Unicode 码点，HTML 经清洗后同样受限；附件按 `attachmentFileIds` 顺序展示，调整顺序需重新审批 |
| 草稿默认值 | `GET /api/v1/notices/draft-defaults`、`PUT /api/v1/notices/draft-defaults` 读取/配置当前租户的发布方式、正文格式与回执方式 |
| 草稿校验 | [NoticeDraft.vue](../../web/src/modules/collaboration/components/NoticeDraft.vue) 预览和保存共用校验。依次检查标题、类型、优先级、受众与目标、正文及发布配置。校验失败后渲染首条提示，聚焦对应字段并滚动弹窗正文，见[公告草稿测试](../../web/tests/collaboration.test.ts) |
| 受众和状态 | `GET /api/v1/notices/audience-options` 需 `notice.create` 或 `notice.edit`。公告页状态下拉通过 `SysDict` 读取会话中的 `notice_status`，可用 `GET /api/v1/dicts/all?codes=notice_status` 单查 |
| 发布前核对 | `GET /api/v1/notices/{id}/publish-preview` 查看发布影响，`POST /api/v1/notices/{id}/cancel-schedule` 取消预约，均需 `notice.publish` |
| 个人确认 | `POST /api/v1/notices/{id}/confirm-receipt` 按个人详情访问范围确认回执 |
| 列表与详情 | `GET /api/v1/notices` 需 `notice.view`，`GET /api/v1/notices/{id}` 复核记录可读性 |
| 创建与预览 | `POST /api/v1/notices`、`POST /api/v1/notices/preview` 需 `notice.create` |
| 编辑、删除与预览 | `PUT /api/v1/notices/{id}`、`DELETE /api/v1/notices/{id}`、`POST /api/v1/notices/{id}/preview` 需 `notice.edit` |
| 公告译文 | `GET /api/v1/notices/{id}/translations`、`PUT /api/v1/notices/{id}/translations` 需 `notice.edit` |
| 审批与撤回 | `POST /api/v1/notices/{id}/approve` 需 `notice.approve`，`POST /api/v1/notices/{id}/withdraw` 需 `notice.withdraw` |
| 发布与预约 | `POST /api/v1/notices/{id}/publish`、`POST /api/v1/notices/{id}/schedule` 需 `notice.publish`，同时校验版本和当前状态 |
| 附件 | `GET /api/v1/notices/{id}/attachments/{fileId}/download`、`GET /api/v1/notices/{id}/attachments/{fileId}/preview` 复核公告和附件授权 |
| 预约调度 | Quartz 触发 `notice_publish` 时，由 `NoticePublishJob.Run` 在当前工作域取到期公告，批量取 `notice.batch_size`。`NoticeFlow.CanDispatch` 在已授权、时间已到且未错过 5 分钟时允许发布。`notice.missed_schedule=AUTO` 允许逾期补发。授权或受众失效等情况转 `RECONFIRM`，任务锁和版本条件更新共同防重 |
| 分发 | `NoticeDistribution` 随公告更新在同一事务发布，CAP 交给 `NoticeDistributionHandler` 处理公告通知和撤回；`NoticeFileReferenceService`（`IFileReference`）与 `NoticeDictionaryReferenceService`（`IDictionaryReferences`）提供附件引用与字典引用保护；`NoticeOrganizationLinkService` 在组织合并/调岗时迁移受众 |
| 个人与管理视角 | `GET /api/v1/notices/mine`、`GET /api/v1/notices/mine/{id}`、`GET /api/v1/notices/mine/unread-count`（个人）；`GET /api/v1/notices/{id}/manage`（管理详情，不记录本人已读）；`GET /api/v1/notices/{id}/receipts`（`notice.receipts.view`）；草稿预览不写入草稿与回执 |

## 6. 常见注意事项与 `AGENTS.md` 红线关联

1. **禁止裸露雪花 ID 与内部枚举码**（一.7）：审计与任务日志中的动作、日志类别、状态一律通过 `OutputLabels` / `logPresentation.ts` 映射为可读中英文；租户显示 `tenantName` 而非 ID。
2. **默认按钮常显置灰**（一.5）：任务列表的「立即执行」「暂停/启用」、缓存「清理」等按钮在条件不满足时常显 `disabled`。
3. **列表与分页**（一.4）：审计、任务历史、在线用户、缓存键列表统一使用 `ListPagination` / `PagedRecords`。
4. **禁止写死业务数据**（二.1）：公告选项来自字典与租户参数。编辑通知规则时使用当前生效值，首建数据来自全局种子，不在表单中补开关或时段。
5. **必填字段严格校验**（二.2）：编辑通知规则须显式提交各开关、时间窗、时区与催办限制；公告须明确提交 `noticeType`、`priority`、`audienceType`。
6. **敏感信息不外泄**：审计默认遮蔽 IP；缓存值脱敏；通知回调地址读取为掩码；邮件与回调的第三方异常不写入日志或返回给调用方。
7. **归档与保留期**：修改保留天数或每日归档时刻前确认备份；`log_archive` 手动执行可提前领取当日归档。

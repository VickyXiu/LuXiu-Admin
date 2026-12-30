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
updated: 2026-12-29
---

# 运维、审计与通知：定时任务调度与执行日志、审计日志、运行监控、通知公告

**一句话结论**：运维模块用「9 个内置任务 + 分布式锁 + 版本化调度」统一驱动后台作业，审计按 `LOGIN`/`OPERATION`/`RUNTIME` 三分类落库并支持在线与归档联查（动作码与 `tenantName` 双语/联查补齐），运行监控覆盖主机、实例、缓存、在线用户与结构差异；通知与公告由协作模块提供受众、回执、预约与多渠道投递。

## 1. 核心代码入口表

| 关注点 | 真实代码路径 |
| --- | --- |
| 任务调度 | `server/src/LuXiu.Core/Modules/Operations/Services/Operations.cs`、`Domain/TaskSchedule.cs`、`SeedData/ScheduledTaskSeed.cs`、`Entity/{ScheduledTask,ScheduledTaskLog}.cs`、`Api/OperationsController.cs` |
| 审计 | `server/src/LuXiu.Core/Modules/Operations/Services/{Audits,AuditChanges,LogTenantNames}.cs`、`Entity/AuditLog.cs`、`Api/{AuditController,SignedAuditController,SignedAuditLogsController}.cs`、`server/src/LuXiu.Web.Entry/Infrastructure/ApiGuard.cs` |
| 归档 | `Services/LogArchives.cs`、`Entity/{LogArchive,LogArchiveSetting}.cs`、`Api/ArchiveController.cs`、`Domain/ArchivePolicy.cs` |
| 监控 | `Services/{HealthProbe,InstanceMonitoring,OnlineUsers,CacheGroups,ManagementLists}.cs`、`Api/{MonitoringController,ExportsController}.cs`、`Entity/InstancePulse.cs`、`server/src/LuXiu.Web.Entry/Infrastructure/{RuntimeLogSpool,StructuredLogging}.cs` |
| 动作码与标签 | `server/src/LuXiu.Core/Localization/{OutputLabels,BuiltInLabels}.cs`；前端 `web/src/modules/operations/logPresentation.ts`、`monitorFormat.ts` |
| 公告 | `server/src/LuXiu.Application/Modules/Collaboration/{Api/NoticesController,Api/SignedNoticesController,Api/OpenGatewayController,Services/Notices,Services/NoticeAudience,Services/NoticeScheduler,Services/NoticeContent,Services/NoticeDistribution,Services/NoticeFiles,Services/NoticeReferences,Services/NoticeOrganizationLink,Domain/NoticeFlow,Domain/AudienceRules,Domain/DeliveryRules,Entity/Notice,Entity/NoticeRead,Entity/NoticeReceipt}.cs` |
| 通知与站内消息 | `Services/{Notifications,NotificationRules,NotificationTemplateService,NotificationDispatcher,NotificationChannels,SmtpEmailChannelSender,Inbox,NotificationSeed}.cs`、`Api/{NotificationsController,NotificationRulesController,NotificationTemplatesController,SignedNotificationsController}.cs`、`Entity/{Notification,NotificationRule,NotificationTemplate}.cs` |
| 前端运维 | `web/src/modules/operations/{OperationsPage,EventLogPage,RuntimeOverview,FleetView,CacheGroups,CacheKeys,SchemaBrowser,InterfaceDocs,TaskExecutionHistory,ScheduleEditor,ArchiveControls,AuditTrace,LogDetail,ClientDetails,ClientValue}.vue`、`components/{CacheCharts,MonitorStats}.vue`、`taskSchedule.ts` |
| 前端公告与消息 | `web/src/modules/collaboration/{NoticesPage,NoticeDraft,NoticeDetail,NoticeFiles,NoticeTranslations,ReceiptList,ReceiptSummary,MessagesPage,InboxLink,PendingBar,HistoryDialog}.vue`、`model.ts`、`notificationRules.ts`（`web/src/modules/settings/NotificationRulesPage.vue`、`NotificationTemplates.vue`） |

## 2. 定时任务调度与执行日志

### 2.1 内置任务（`ScheduledTaskSeed` 实查 9 个）

| 编码 | 名称 | 默认触发 | 作用域 | 说明 |
| --- | --- | --- | --- | --- |
| `oa_sla` | 审批时限扫描 | `oa.sla_scan_ms`（默认 60000ms） | 每租户互斥 | `OaSchedule.Run` 扫描到期任务并执行超时策略 |
| `notice_publish` | 公告预约发布扫描 | `Notice:TickMs`（1000ms） | 每租户互斥 | `NoticeScheduler.Run` |
| `file_purge` | 文件回收站清理 | `Files:CleanupIntervalMs`（15000ms） | 每租户互斥 | 清理到期回收站对象 |
| `log_archive` | 日志归档 | 每日 `LogArchiveSetting.RunAt`（默认 `00:00`） | 每租户互斥 | 受 `auto_archive_enabled` 与 `LogArchive:CheckIntervalMs`（30000ms）约束 |
| `tenant_expiry` | 租户到期提醒统计 | `Tenants:TickMs`（60000ms） | 平台互斥 | 仅平台库执行 `ExpiryReminders.Run` |
| `log_replay` | 运行日志补写 | `RuntimeLog:RetryMs`（2000ms） | **按实例** | `RuntimeLogSpool.Replay`，允许同节点失败记录单次重试 |
| `notice_presence` | 公告调度心跳 | `TaskSchedule:PresenceMs`（1000ms） | **按实例** | 写入 `sys_instance_pulse` |
| `mail_delivery` | 邮件投递 | `mail.delivery_interval_ms`（2000ms） | 每租户互斥 | `NotificationDispatcher.Poll` |
| `api_key_revocation` | 过期开放应用撤销 | `TaskSchedule:KeyTickMs`（15000ms） | 每租户互斥 | 清理过期幂等记录并停用过期应用 |

### 2.2 调度规则

```mermaid
flowchart TB
  W["NoticeWorker（周期 min(1000, Notice:TickMs)）"] --> P["Operations.Poll(cancellation, checkArchive)"]
  P --> T["遍历启用租户 → db.InTenant(tenant, PollCurrent)"]
  T --> D{"任务 status=1 且 Known(code)?"}
  D -- 否 --> S["跳过"]
  D -- 是 --> U["Due(task)：首次/重新启用/改计划用 next_run_at；本机任务按本节点最近一次非 SKIPPED_LOCKED 执行推算"]
  U --> M{"到期?"}
  M -- 否 --> S
  M -- 是 --> A{"log_archive 需 auto_archive_enabled 且到达检查窗口"}
  A -- 否 --> S
  A -- 是 --> F{"MisfirePolicy 为 IGNORE/SKIP 且已错过?"}
  F -- 是 --> N["仅推进 next_run_at"]
  F -- 否 --> X["Execute(task, SCHEDULED)"]
  X --> L["抢锁 task:{tenant}:{code}[:{node}]（失败 → SKIPPED_LOCKED / TASK_RUNNING）"]
  L --> R["Run(task)：按 code 分派；写 ScheduledTaskLog + RUNTIME 审计"]
```

| 规则 | 说明 |
| --- | --- |
| 表达式 | 六段 Cron（`Cronos`，`CronFormat.IncludeSeconds`，最左为秒）或 `<毫秒>ms` 间隔（1000–86400000）；时区取租户参数 `log_archive.zone`；无效日期与无界表达式返回 `TASK_SCHEDULE_INVALID` |
| 错过策略 | `DEFAULT` / `FIRE_ONCE` 最多补执行一次；`IGNORE` / `SKIP` 跳过并推进下次时间 |
| 状态 | `1` 自动运行、`2` 暂停但允许手动执行、`3` 禁用（不可触发） |
| 锁 | 集群任务按 `租户+任务名` 互斥，本机任务（`log_replay`、`notice_presence`）按 `租户+任务名+节点` 互斥；抢锁失败返回 409 并记录 `SKIPPED_LOCKED` |
| 并发保护 | 执行前重新读取任务行，版本变化或状态变化即中止；`log_archive` 额外受 `log_archive.max_run_seconds`（默认 1800 秒）时限 |
| 手动执行 | `POST /api/v1/ops/tasks/{id}/trigger`（`ops.manage`，触发类型 `MANUAL`）；重试 `POST /api/v1/ops/tasks/{id}/logs/{logId}/retry` 仅允许 `log_replay` 的同节点失败记录（`MANUAL_RETRY`，记录 `retry_of_id` / `retried_by_id`） |
| 在线调整 | `PUT /api/v1/ops/tasks/{id}/status`、`PUT /api/v1/ops/tasks/{id}/schedule`（`ops.manage`）；改计划会清空归档策略的 `run_at`（改用 Cron） |
| 执行历史 | `GET /api/v1/ops/tasks/{id}/logs`（`ops.view`，支持 `source=LIVE`、`ARCHIVE` 或 `ALL`、结果、触发方式、节点、时间区间、关键词）、`GET .../logs/{logId}`、`GET .../logs/{logId}/replay`（联查该次执行的运行日志） |
| 调度与筛选 | `ScheduleEditor.vue` 读取 `task_schedule_mode`、`task_misfire_policy`。`TaskExecutionHistory.vue` 按 `log_source`、`task_trigger_type`、`task_result` 筛选，执行列表与回放事件各有紧凑表格及独立分页 |
| 审计 | 每次执行写入 `sys_audit_log`（`LogType=RUNTIME`、`Resource=任务编码`、`Action=触发类型`、`StatusCode=200/409/500`） |

## 3. 审计日志

`EventLogPage.vue` 使用 `log_type`、`log_level`、`log_source` 和 `access_realm` 选择日志类型、级别、来源及空间。`TaskExecutionHistory.vue` 与 `AuditTrace.vue` 复用 `log_source`。日志结果和锁定历史分别通过 `booleanOptions` 转换 `log_result`、`lock_state` 的字符串选项。

`AuditTrace.vue` 将关联日志和任务执行分表分页，`LogDetail.vue` 分页展示字段明细。这些弹窗沿用 [PageDialog 与 AdaptiveTable](../foundation/frontend-and-ui.md) 的限高、内部滚动和贴底分页规则。

### 3.1 模型（`sys_audit_log`）

| 字段 | 说明 |
| --- | --- |
| `log_type` | `LOGIN` / `OPERATION` / `RUNTIME`（`Audits.Category(action, status)`：状态 ≥500 为 `RUNTIME`；动作 `LOGIN`/`LDAPLOGIN`/`OAUTHCALLBACK`/`LOGOUT`/`REFRESH` 为 `LOGIN`；其余为 `OPERATION`） |
| `operator_id` / `operator_account` / `action` / `resource` | 操作者与动作、控制器名 |
| `request_path` / `http_method` / `status_code` / `duration_ms` | 请求与耗时 |
| `ip` / `browser` / `operating_system` / `ip_region` / `is_intranet` | 客户端信息（UAParser 读取最长 512 字符 UA；IP2Region 离线归属地；回环/内网返回 `is_intranet=true`、`ip_region="内网"`） |
| `trace_id` / `instance_id` / `exception_type` | 联查标识、执行实例、异常类型（不含堆栈与原文） |
| `target_tenant_id` / `tenant_id` | 操作目标租户与日志所属租户 |
| `changes_json` | 授权审计的字段变更快照（仅非 GET 且状态 <400 时记录，`AuditChanges`） |
| `detail` | 附加说明（如 `FULL_IP_EXPORT`、`{}`） |
| 运行期附加 | `tenant_name`（联查补齐）、`target_tenant_name`（仅导出）、`level`（INFO/WARN/ERROR）、`source`（`LIVE`/`ARCHIVE`） |

### 3.2 写入与查询

| 规则 | 实现 |
| --- | --- |
| 写入时机 | `ApiGuard`：非 GET 请求或出现 5xx 时写审计；`RuntimeLogSpool` 在运行日志入库失败时加密暂存，由 `log_replay` 任务按作用域与原事件编号补写 |
| 权限 | 列表与详情需 `audit.view`（当前租户；平台可跨租户）；查看完整来源地址与明文导出另需 `audit.ip`（操作本身留痕） |
| IP 脱敏 | 默认遮蔽：IPv4 只保留前两段（`a.b.*.*`），其他为 `****`；仅 `audit.ip` 可还原 |
| 筛选 | 日志类别、域（`TENANT`/`PLATFORM`）、来源（`LIVE`/`ARCHIVE`/`ALL`）、成功/失败、状态码、请求路径、实例、异常类型、租户、操作账号、动作、`traceId`、关键词、时间区间；旧记录按 `log_type` 为空时的历史规则回推分类 |
| 联查 | `GET /api/v1/audit/correlations/{traceId}`：合并在线与归档的审计日志、任务执行记录，以及（需 `openapi.view`）开放调用记录 |
| 详情增强 | `DisplayDetail` 在鉴权后把 `changes_json` 中引用的组织、账号、角色、岗位、菜单、区划、套餐 ID 解析为当前可见名称（不回写历史快照，也不扩展开放接口披露范围） |
| `tenantName` | `LogTenantNames.Fill` 在鉴权、筛选与分页之后一次性从主库解析日志与任务记录所属租户名称；导出时平台可额外解析获准查看的目标租户名称 |
| 动作码双语 | `OutputLabels.Action` 将 `LOGIN`/`LOGOUT`/`CHANGE_TENANT`/`REFRESH`/`CREATE`/`UPDATE`/`DELETE`/`SETSTATUS`/`SAVE`/`EXPORT`/`PUBLISH`/`DETAIL`/`PREVIEW`/`UPLOAD`/`DOWNLOAD`/`LDAPLOGIN`/`OAUTHCALLBACK` 与 `ADD*`/`EDIT*`/`DELETE*` + 实体（用户/组织/角色/岗位）映射为当前语言文案；`LogType` 映射为 `audit.login.title` / `audit.operations.title` / `audit.runtime.title`；前端 `logPresentation.ts` 提供 `actionLabel` 等展示映射 |
| 导出 | `POST /api/v1/audit/logs/export`（`audit.view`，完整 IP 需 `audit.ip`）；开放接口另有 `tenant.audit.*` / `platform.log.*` 导出端点 |
| 归档 | `LogArchiveSetting`：审计 90 天、运行 30 天、开放调用 90 天、任务 30 天（可配，上限 3650），`auto_archive_enabled` 默认开，`run_at` 默认 `00:00`；`GET /api/v1/audit/archive-settings`、`PUT /api/v1/audit/archive-settings`、`POST /api/v1/audit/archive-settings/run`、`GET /api/v1/audit/archive-settings/limits`、`GET /api/v1/audit/runtime-logs` |

## 4. 运行监控

| 能力 | 接口（权限） | 说明 |
| --- | --- | --- |
| 主机概览 | `GET /api/v1/ops/overview`（`ops.view`） | 运行时版本、机器名、启动时间、运行时长、工作集、GC 次数、主库健康、Redis 模式与延迟 |
| 在线用户 | `GET /api/v1/ops/online-users`、`GET /api/v1/ops/online-users/{sid}`、`POST /api/v1/ops/online-users/{sid}/kick`（`ops.view` / `ops.manage`） | 按访问令牌有效期展示；Redis 有序集合索引；强退同时吊销刷新资格 |
| 实例 | `GET /api/v1/ops/instances`、`GET /api/v1/ops/instances/{nodeId}`（`ops.view`） | `sys_instance_pulse` 心跳与实例状态 |
| 结构直达 | `RuntimeOverview.vue` → `/ops-schema`（`ops.view`） | `SchemaBrowser.vue` 由运维监控进入，无独立种子菜单 |
| 性能 | `GET /api/v1/ops/performance`（`ops.view`） | SQL 分类统计（实例启动后累计）与最近 50 条慢调用（仅操作类型、耗时、结果、请求编号、时间），复用 `Database:SqlDiagnostics:SlowSqlThreshold` |
| 结构浏览 | `GET /api/v1/ops/schema/tables`（`ops.view`） | 按迁移计划比对物理表结构 |
| 缓存 | `GET /api/v1/ops/cache/groups`、`GET /api/v1/ops/cache/summary`、`GET /api/v1/ops/cache/keys`、`GET /api/v1/ops/cache/keys/{id}`（`ops.view`）；`POST /api/v1/ops/cache/clear`、`DELETE /api/v1/ops/cache/keys/{id}`（`ops.manage`） | 缓存数含本节点业务条目与命名空间内 Redis 条目；字典与译文按共享代次失效；敏感值脱敏，普通字符串最多预览 4 KiB，集合仅显示类型；会话组只读 |
| 接口文档 | `GET /api/v1/ops/interface-docs`、`GET /api/v1/ops/interface-docs/export`（`ops.view`） | 在线接口说明与导出 |
| 健康检查 | `GET /health`、`GET /health/live`、`GET /health/ready`（匿名） | `HealthProbe` 按 `Operations:Health:*` 超时探测主库与缓存，依赖不可用返回 503，结果按 `ResultCacheMs` 缓存 |
| 管理导出 | `POST /api/v1/exports/{resource}` | 见 [接口契约与错误体系](../foundation/api-and-errors.md) |

## 5. 通知、站内消息与公告

### 5.1 站内消息与通知规则

| 能力 | 规则 |
| --- | --- |
| 消息 | `sys_notification`：接收人、业务类型与版本、标题、摘要、渠道、投递状态、是否业务办结、跳转路径、阅读时间、办结时间、下次投递/催办时间、催办日期与次数、是否需人工关注、最近投递结果；投递状态为 `PENDING`/`SENT`/`ATTENTION`/`READ`/`CLOSED` 五态（`DeliveryRules.Known` + `CanMove` 约束迁移，读消息不结束业务、业务关闭后不可回退）；分类由 `Notifications.Category(businessType)` 归入 `NOTICE` / `APPROVAL` / `TENANT_EXPIRY` / `SECURITY` / `SYSTEM`；跳转路径经 `DeliveryRules.Safe`/`Target` 白名单归一（仅站内路径与数字详情编号）；个人可标记已读，**不能删除** |
| 接口 | `GET /api/v1/notifications`、`GET /api/v1/notifications/unread-count`、`POST /api/v1/notifications/{id}/read`、`POST /api/v1/notifications/read-all`；开放接口 `GET /api/v1/open/messages`（`messages.read`） |
| 消息筛选 | `MessagesPage.vue` 通过 `SysDict` 读取 `notify_category` 和 `notify_business_type`，按分类和业务类型过滤 |
| 规则列表 | `GET /api/v1/notification-rules`（`settings.view` 或 `settings.manage`）返回 `NotificationRuleView[]`。每个业务类型一项，未保存时仅 `businessType` 与 `hasWebhookUrl=false` 有值，其他业务字段及版本为空 |
| 模板 | `GET /api/v1/notification-templates` 按业务、渠道、语言查询，`POST /api/v1/notification-templates/preview` 只渲染不投递，二者允许 `settings.view` 或 `settings.manage`。`PUT /api/v1/notification-templates` 保存覆写，需 `settings.manage` |
| 投递 | `NotificationDispatcher` 按租户抢锁轮询到期投递；`ChannelRouter` 路由到 `InboxChannelSender`、`SmtpEmailChannelSender`、`WebhookChannelSender`；未配置的外部渠道返回 `ATTENTION` 且不回显底层异常；静默时段暂缓，业务办结时关闭各渠道记录；外部接收方应允许重复投递 |
| 邮件 | `mail.mode` 默认 `CAPTURE`（写入 `mail.capture_folder`，留空用 `Storage.Directory/mail`）；切换 `SMTP` 前需配置 `mail.host`/`from`/`port`/`transport` 及账号口令；连接/读/写分别限时 5000ms；`mail.delivery_interval_ms` 变更会同步任务间隔 |
| 回调 | 见 [接口契约与错误体系](../foundation/api-and-errors.md) 的回调章节（`notification.allowed_webhook_origins` 白名单、不跟随重定向） |
| 实时 | 投递成功后通过 `IRealtime` 推送 `notificationChanged`（未读数）与 `pendingChanged`（待办） |

#### 配置和试投递

`NotificationSeed.Apply` 与 `CopyTo` 只补种、复制双语模板。平台与企业分别保存规则，未配置时不生成策略、不入队、不投递。`NotificationRulesPage.vue` 保持表单空白，未保存时试投递按钮常显禁用。`POST /api/v1/notification-rules/{businessType}/test` 需 `settings.manage`，无已保存规则返回 404，已有规则按当前账号逐渠道试投递，不修改业务待办。

`PUT /api/v1/notification-rules/{businessType}` 需 `settings.manage`。`RuleInput` 和 `NotificationPolicy.Validate` 要求以下 10 项全部显式提交，即使关闭催办也要填写间隔与上限。

| 字段 | 校验 |
| --- | --- |
| `enabled`、`inboxEnabled`、`emailEnabled`、`webhookEnabled`、`reminderEnabled` | 五个布尔值均需提交，站内、邮件、回调至少开启一种 |
| `workdayStartHour`、`workdayEndHour` | 0 ≤ 开始 < 结束 ≤ 24 |
| `timeZoneId` | 有效时区，非空且不超过 64 字符 |
| `reminderIntervalMinutes`、`dailyReminderLimit` | 间隔 30–1440 分钟，每日 1–10 次 |

`version` 用于并发校验。省略 `webhookUrl` 或发送 `******` 保留已存地址。显式 `null`、空串或纯空白表示清除，须同时关闭回调渠道。启用回调必须有有效地址。地址加密保存，已有地址仅返回掩码。`ExpiryReminders.Run` 只有在队列实际接收提醒后才写 `QueuedAt`，无规则、已禁用、没有接收人或可用渠道均不计入队成功。

`notificationRules.ts` 使用 `url` 控件。`DynamicFormControl.vue` 设置 `autocomplete="off"` 并用 `-webkit-text-security: disc` 遮罩输入，减少浏览器误填。已有地址时，`NotificationRulesPage.vue` 始终显示清除选项，只有明确关闭回调、未填新地址且未忙碌时才能勾选。选中后禁用回调开关与地址输入，提交 `webhookUrl: null`。

### 5.2 公告

`NoticeDraft.vue` 通过 `notice_audience` 选择受众。`SettingsOptions.vue` 通过 `notice_content_format`、`expiry_channel` 分别选择公告正文格式和到期提醒渠道。

| 规则 | 说明 |
| --- | --- |
| 权限 | `notice.view` + 具体动作：`notice.create`、`notice.edit`、`notice.approve`、`notice.publish`、`notice.withdraw`、`notice.receipts.view` |
| 状态流转 | `NoticeFlow`：`DRAFT` →（`APPROVAL` 模式）`APPROVED` → `SCHEDULED` → `PUBLISHED` → `WITHDRAWN`；`DIRECT` 模式可由草稿直接发布/预约；预约无法兑现时转 `RECONFIRM`；实质性改稿（`Revise`）递增 `content_version`、回到 `DRAFT` 并撤销原审批与预约 |
| 可执行动作 | `NoticeFlow.Actions` 按权限 + 状态 + 受众资格计算：`edit`、`delete`、`approve`、`publish`、`schedule`、`cancelSchedule`、`withdraw`、`confirmReceipt`、`viewReceipts` |
| 版本校验 | `NoticeFlow.Ensure`：记录 `version` 必填；审批与发布必须携带匹配的 `contentVersion`（`NOTICE_CONTENT_CONFLICT`） |
| 受众 | `NoticeAudience`：`Options`（可选组织/岗位/角色/用户）、`Validate`（按类型校验）、`Handlers`（具备指定权限的处理人）、`Recipients` / `Current`（实时归属或快照）、`Reader`（阅读判定）、`Preview`（发布预演）；参数 `notice.audience_mode`（`CURRENT_DEPT`/`SNAPSHOT`）、`notice.audience_children`（是否展开下级部门） |
| 回执 | `notice.receipt_mode`：`NONE`/`AUTO`（打开即回执）/`MANUAL`（主动确认）；指定人员时按有效人员去重固定分母（`ExpectedReceiptCount`）；动态受众不提供固定分母；回执待办指向 `/messages?category=NOTICE`。`ReceiptList.vue` 在汇总下以紧凑表格显示人员、组织与回执时间，分页贴底 |
| 正文 | `notice.content_format`：`PLAIN`/`HTML`；正文与译文最多 100 万 Unicode 码点，HTML 经清洗后同样受限；附件按 `attachmentFileIds` 顺序展示，调整顺序需重新审批 |
| 草稿默认值 | `GET /api/v1/notices/draft-defaults`、`PUT /api/v1/notices/draft-defaults` 读取/配置当前租户的发布方式、正文格式与回执方式 |
| 草稿校验 | [NoticeDraft.vue](../../web/src/modules/collaboration/NoticeDraft.vue) 预览和保存共用校验。依次检查标题、类型、优先级、受众与目标、正文及发布配置。校验失败后渲染首条提示，聚焦对应字段并滚动弹窗正文，见[公告草稿测试](../../web/tests/collaboration.test.ts) |
| 受众和状态 | `GET /api/v1/notices/audience-options` 需 `notice.create` 或 `notice.edit`。公告页状态下拉通过 `SysDict` 读取会话中的 `notice_status`，可用 `GET /api/v1/dicts/all?codes=notice_status` 单查 |
| 发布前核对 | `GET /api/v1/notices/{id}/publish-preview` 查看发布影响，`POST /api/v1/notices/{id}/cancel-schedule` 取消预约，均需 `notice.publish` |
| 个人确认 | `POST /api/v1/notices/{id}/confirm-receipt` 按个人详情访问范围确认回执 |
| 预约调度 | `NoticeScheduler`（`INoticeSchedule`）：默认每 1 秒检查已启用且有效的企业，每轮每家最多 `notice.batch_size`（100）条；`CanDispatch` 要求预约时间已到且未超过 5 分钟；错过超过 5 分钟、发布人失去权限或受众失效时转 `RECONFIRM`；多实例通过任务锁与公告版本条件更新防止重复发布 |
| 分发 | 发布与撤回事件随公告更新同事务提交（`NoticeDistribution`），站内通知异步分发；`NoticeFiles`（`IFileReference`）与 `NoticeReferences`（`IDictionaryReferences`）提供附件引用与字典引用保护；`NoticeOrganizationLink` 在组织合并/调岗时迁移受众 |
| 个人与管理视角 | `GET /api/v1/notices/mine`、`/notices/mine/{id}`、`/notices/mine/unread-count`（个人）；`GET /api/v1/notices/{id}/manage`（管理详情，不记录本人已读）；`GET /api/v1/notices/{id}/receipts`（`notice.receipts.view`）；草稿预览不写入草稿与回执 |

## 6. 常见注意事项与 `AGENTS.md` 红线关联

1. **禁止裸露雪花 ID 与内部枚举码**（一.7）：审计与任务日志中的动作、日志类别、状态一律通过 `OutputLabels` / `logPresentation.ts` 映射为可读中英文；租户显示 `tenantName` 而非 ID。
2. **默认按钮常显置灰**（一.5）：任务列表的「立即执行」「暂停/启用」、缓存「清理」等按钮在条件不满足时常显 `disabled`。
3. **列表与分页**（一.4）：审计、任务历史、在线用户、缓存键列表统一使用 `ListPagination` / `PagedRecords`。
4. **禁止写死业务数据**（二.1）：公告选项来自字典与租户参数。未保存规则时不提供默认开关或时段。
5. **必填字段严格校验**（二.2）：编辑通知规则须显式提交各开关、时间窗、时区与催办限制；公告须明确提交 `noticeType`、`priority`、`audienceType`。
6. **敏感信息不外泄**：审计默认遮蔽 IP；缓存值脱敏；通知回调地址读取为掩码；邮件与回调的第三方异常不写入日志或返回给调用方。
7. **归档与保留期**：修改保留天数或每日归档时刻前确认备份；`log_archive` 手动执行可提前领取当日归档。
8. **Git 纪律**（三.4）：未经负责人明确指示，禁止 `git commit` / `git push`。

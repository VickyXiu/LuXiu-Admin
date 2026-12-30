namespace LuXiu.Core;

/// <summary>文件可见范围。</summary>
[DictEnum("file_visibility")]
public enum FileVisibilityEnum
{
    /// <summary>按数据范围。</summary>
    [Option("SCOPE", "按数据范围", "By data scope", "")] Scope,
    /// <summary>本组织或所有人。</summary>
    [Option("ORG", "本组织或所有人", "Organization or owner", "")] Org,
    /// <summary>仅所有人。</summary>
    [Option("PRIVATE", "仅所有人", "Owner only", "")] Private,
}

/// <summary>公告受众类型。</summary>
[DictEnum("notice_audience")]
public enum NoticeAudienceEnum
{
    /// <summary>全体成员。</summary>
    [Option("ALL", "全体成员", "All members", "")] All,
    /// <summary>指定组织。</summary>
    [Option("ORG", "指定组织", "Organizations", "")] Org,
    /// <summary>指定角色。</summary>
    [Option("ROLE", "指定角色", "Roles", "")] Role,
    /// <summary>指定成员。</summary>
    [Option("USER", "指定成员", "Selected members", "")] User,
}

/// <summary>日志来源。</summary>
[DictEnum("log_source")]
public enum LogSourceEnum
{
    /// <summary>在线日志。</summary>
    [Option("LIVE", "在线日志", "Online logs", "")] Live,
    /// <summary>归档日志。</summary>
    [Option("ARCHIVE", "归档日志", "Archived logs", "")] Archive,
    /// <summary>全部结果。</summary>
    [Option("ALL", "全部结果", "All results", "")] All,
}

/// <summary>日志类型。</summary>
[DictEnum("log_type")]
public enum LogTypeEnum
{
    /// <summary>登录日志。</summary>
    [Option("LOGIN", "登录日志", "Sign-in logs", "")] Login,
    /// <summary>操作日志。</summary>
    [Option("OPERATION", "操作日志", "Activity logs", "")] Operation,
    /// <summary>运行日志。</summary>
    [Option("RUNTIME", "运行日志", "Runtime logs", "")] Runtime,
}

/// <summary>日志级别。</summary>
[DictEnum("log_level")]
public enum LogLevelEnum
{
    /// <summary>信息。</summary>
    [Option("INFO", "信息", "Info", "")] Info,
    /// <summary>警告。</summary>
    [Option("WARN", "警告", "Warning", "")] Warn,
    /// <summary>错误。</summary>
    [Option("ERROR", "错误", "Error", "")] Error,
}

/// <summary>所属空间。</summary>
[DictEnum("access_realm")]
public enum AccessRealmEnum
{
    /// <summary>平台。</summary>
    [Option("PLATFORM", "平台", "Platform", "")] Platform,
    /// <summary>企业。</summary>
    [Option("TENANT", "企业", "Tenant", "")] Tenant,
}

/// <summary>日志结果。</summary>
[DictEnum("log_result")]
public enum LogResultEnum
{
    /// <summary>成功。</summary>
    [Option("true", "成功", "Success", "")] Success,
    /// <summary>失败。</summary>
    [Option("false", "失败", "Failure", "")] Failure,
}

/// <summary>公告正文格式。</summary>
[DictEnum("notice_content_format")]
public enum NoticeContentFormatEnum
{
    /// <summary>富文本。</summary>
    [Option("HTML", "富文本", "Rich text", "")] Html,
    /// <summary>纯文本。</summary>
    [Option("PLAIN", "纯文本", "Plain text", "")] Plain,
}

/// <summary>到期提醒渠道。</summary>
[DictEnum("expiry_channel")]
public enum ExpiryChannelEnum
{
    /// <summary>站内消息。</summary>
    [Option("IN_APP", "站内消息", "In-app", "")] InApp,
    /// <summary>邮件。</summary>
    [Option("EMAIL", "邮件", "Email", "")] Email,
    /// <summary>站内消息和邮件。</summary>
    [Option("BOTH", "站内消息和邮件", "In-app and email", "")] Both,
}

/// <summary>开放接口记录模式。</summary>
[DictEnum("open_record_mode")]
public enum OpenRecordModeEnum
{
    /// <summary>记录脱敏摘要。</summary>
    [Option("SUMMARY", "记录脱敏摘要", "Redacted summaries", "")] Summary,
    /// <summary>仅元数据。</summary>
    [Option("METADATA", "仅元数据", "Metadata only", "")] Metadata,
}

/// <summary>审批回调投递状态。</summary>
[DictEnum("oa_delivery_state")]
public enum OaDeliveryStateEnum
{
    /// <summary>待投递。</summary>
    [Option("PENDING", "待投递", "Pending", "")] Pending,
    /// <summary>投递中。</summary>
    [Option("SENDING", "投递中", "Sending", "")] Sending,
    /// <summary>已送达。</summary>
    [Option("DELIVERED", "已送达", "Delivered", "")] Delivered,
    /// <summary>待重试。</summary>
    [Option("RETRY", "待重试", "Retry scheduled", "")] Retry,
    /// <summary>失败。</summary>
    [Option("FAILED", "失败", "Failed", "")] Failed,
}

/// <summary>审批回调事件。</summary>
[DictEnum("oa_hook_event")]
public enum OaHookEventEnum
{
    /// <summary>发起申请。</summary>
    [Option("START", "发起申请", "Request started", "")] Start,
    /// <summary>待办到达。</summary>
    [Option("ARRIVE", "待办到达", "Task assigned", "")] Arrive,
    /// <summary>同意意见。</summary>
    [Option("APPROVE", "同意意见", "Approval vote", "")] Approve,
    /// <summary>拒绝意见。</summary>
    [Option("REJECT", "拒绝意见", "Rejection vote", "")] Reject,
    /// <summary>退回申请。</summary>
    [Option("RETURN", "退回申请", "Request returned", "")] Return,
    /// <summary>撤回申请。</summary>
    [Option("WITHDRAW", "撤回申请", "Request withdrawn", "")] Withdraw,
    /// <summary>任务超时。</summary>
    [Option("TIMEOUT", "任务超时", "Task overdue", "")] Timeout,
    /// <summary>通过办结。</summary>
    [Option("APPROVED", "通过办结", "Approved and closed", "")] Approved,
    /// <summary>拒绝办结。</summary>
    [Option("REJECTED", "拒绝办结", "Rejected and closed", "")] Rejected,
    /// <summary>终止办结。</summary>
    [Option("TERMINATED", "终止办结", "Terminated", "")] Terminated,
}

/// <summary>账号锁定状态。</summary>
[DictEnum("lock_state")]
public enum LockStateEnum
{
    /// <summary>锁定中。</summary>
    [Option("true", "锁定中", "Locked", "")] Locked,
    /// <summary>已解锁。</summary>
    [Option("false", "已解锁", "Unlocked", "")] Released,
}

/// <summary>报表聚合函数。</summary>
[DictEnum("report_aggregate")]
public enum ReportAggregateEnum
{
    /// <summary>数量。</summary>
    [Option("count", "数量", "Count", "")] Count,
    /// <summary>合计。</summary>
    [Option("sum", "合计", "Sum", "")] Sum,
    /// <summary>平均值。</summary>
    [Option("avg", "平均值", "Average", "")] Avg,
    /// <summary>最小值。</summary>
    [Option("min", "最小值", "Minimum", "")] Min,
    /// <summary>最大值。</summary>
    [Option("max", "最大值", "Maximum", "")] Max,
}

/// <summary>报表排序方向。</summary>
[DictEnum("report_sort_direction")]
public enum ReportSortDirectionEnum
{
    /// <summary>升序。</summary>
    [Option("ASC", "升序", "Ascending", "")] Asc,
    /// <summary>降序。</summary>
    [Option("DESC", "降序", "Descending", "")] Desc,
}

/// <summary>通知分类。</summary>
[DictEnum("notify_category")]
public enum NotifyCategoryEnum
{
    /// <summary>公告。</summary>
    [Option("NOTICE", "公告", "Announcements", "")] Notice,
    /// <summary>审批。</summary>
    [Option("APPROVAL", "审批", "Approvals", "")] Approval,
    /// <summary>到期提醒。</summary>
    [Option("TENANT_EXPIRY", "到期提醒", "Expiry reminders", "")] TenantExpiry,
    /// <summary>安全。</summary>
    [Option("SECURITY", "安全", "Security", "")] Security,
    /// <summary>系统。</summary>
    [Option("SYSTEM", "系统", "System", "")] System,
}

/// <summary>通知业务类型。</summary>
[DictEnum("notify_business_type")]
public enum NotifyBusinessTypeEnum
{
    /// <summary>公告审批。</summary>
    [Option("NOTICE_APPROVAL", "公告审批", "Notice approval", "")] NoticeApproval,
    /// <summary>公告发布。</summary>
    [Option("NOTICE_PUBLISH", "公告发布", "Notice publication", "")] NoticePublish,
    /// <summary>公告回执。</summary>
    [Option("NOTICE_RECEIPT", "公告回执", "Notice receipt", "")] NoticeReceipt,
    /// <summary>租户到期。</summary>
    [Option("TENANT_EXPIRY", "租户到期", "Tenant expiry", "")] TenantExpiry,
    /// <summary>系统提醒。</summary>
    [Option("SYSTEM_ALERT", "系统提醒", "System alert", "")] SystemAlert,
    /// <summary>待我审批。</summary>
    [Option("OA_APPROVAL", "待我审批", "Pending my review", "")] OaApproval,
    /// <summary>审批抄送。</summary>
    [Option("OA_CC", "审批抄送", "Copied to me", "")] OaCc,
    /// <summary>审批退回。</summary>
    [Option("OA_RETURN", "审批退回", "Request returned", "")] OaReturn,
    /// <summary>审批结束。</summary>
    [Option("OA_FINISHED", "审批结束", "Review completed", "")] OaFinished,
    /// <summary>审批催办。</summary>
    [Option("OA_REMINDER", "审批催办", "Review reminder", "")] OaReminder,
}

/// <summary>任务调度方式。</summary>
[DictEnum("task_schedule_mode")]
public enum TaskScheduleModeEnum
{
    /// <summary>Cron 表达式。</summary>
    [Option("CRON", "Cron 表达式", "Cron expression", "")] Cron,
    /// <summary>固定间隔。</summary>
    [Option("INTERVAL", "固定间隔", "Fixed interval", "")] Interval,
}

/// <summary>任务错过执行策略。</summary>
[DictEnum("task_misfire_policy")]
public enum TaskMisfirePolicyEnum
{
    /// <summary>默认策略（补执行一次）。</summary>
    [Option("DEFAULT", "默认策略（补执行一次）", "Default policy (run once)", "")] Default,
    /// <summary>补执行一次。</summary>
    [Option("FIRE_ONCE", "补执行一次", "Run once after a missed trigger", "")] FireOnce,
    /// <summary>忽略错过的触发。</summary>
    [Option("IGNORE", "忽略错过的触发", "Ignore missed triggers", "")] Ignore,
    /// <summary>跳过错过的执行。</summary>
    [Option("SKIP", "跳过错过的执行", "Skip missed runs", "")] Skip,
}

/// <summary>任务触发方式。</summary>
[DictEnum("task_trigger_type")]
public enum TaskTriggerTypeEnum
{
    /// <summary>定时触发。</summary>
    [Option("SCHEDULED", "定时触发", "Scheduled", "")] Scheduled,
    /// <summary>手动触发。</summary>
    [Option("MANUAL", "手动触发", "Manual", "")] Manual,
    /// <summary>手动重试。</summary>
    [Option("MANUAL_RETRY", "手动重试", "Manual retry", "")] ManualRetry,
}

/// <summary>任务执行结果。</summary>
[DictEnum("task_result")]
public enum TaskResultEnum
{
    /// <summary>执行成功。</summary>
    [Option("SUCCESS", "执行成功", "Succeeded", "")] Success,
    /// <summary>执行失败。</summary>
    [Option("FAILED", "执行失败", "Failed", "")] Failed,
    /// <summary>已有任务执行，已跳过。</summary>
    [Option("SKIPPED_LOCKED", "已有任务执行，已跳过", "Skipped because the task was already running", "")] SkippedLocked,
}

/// <summary>代码生成模板类型。</summary>
[DictEnum("codegen_template_category")]
public enum CodegenTemplateCategoryEnum
{
    /// <summary>单表增删改查。</summary>
    [Option("CRUD", "单表增删改查", "Single table", "")] Crud,
    /// <summary>树形表。</summary>
    [Option("TREE", "树形表", "Tree table", "")] Tree,
    /// <summary>主子表。</summary>
    [Option("SUB", "主子表", "Master–detail table", "")] Sub,
}

/// <summary>表单字段类型。</summary>
[DictEnum("form_field_kind")]
public enum FormFieldKindEnum
{
    /// <summary>单行文本。</summary>
    [Option("text", "单行文本", "Single-line text", "")] Text,
    /// <summary>多行文本。</summary>
    [Option("textarea", "多行文本", "Multiline text", "")] TextArea,
    /// <summary>整数。</summary>
    [Option("integer", "整数", "Integer", "")] Integer,
    /// <summary>下拉选择。</summary>
    [Option("select", "下拉选择", "Select", "")] Select,
    /// <summary>人员选择。</summary>
    [Option("user", "人员选择", "People picker", "")] User,
    /// <summary>开关。</summary>
    [Option("switch", "开关", "Switch", "")] Switch,
    /// <summary>日期。</summary>
    [Option("date", "日期", "Date", "")] Date,
}

/// <summary>打印纸张规格。</summary>
[DictEnum("print_paper_size")]
public enum PrintPaperSizeEnum
{
    /// <summary>A3 纸。</summary>
    [Option("A3", "A3 纸", "A3 paper", "")] A3,
    /// <summary>A4 纸。</summary>
    [Option("A4", "A4 纸", "A4 paper", "")] A4,
    /// <summary>A5 纸。</summary>
    [Option("A5", "A5 纸", "A5 paper", "")] A5,
    /// <summary>美式信纸。</summary>
    [Option("LETTER", "美式信纸", "US Letter", "")] Letter,
}

/// <summary>打印方向。</summary>
[DictEnum("print_orientation")]
public enum PrintOrientationEnum
{
    /// <summary>纵向。</summary>
    [Option("PORTRAIT", "纵向", "Portrait", "")] Portrait,
    /// <summary>横向。</summary>
    [Option("LANDSCAPE", "横向", "Landscape", "")] Landscape,
}

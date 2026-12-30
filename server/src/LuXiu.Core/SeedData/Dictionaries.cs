using System.Reflection;

namespace LuXiu.Core;

/// <summary>一组内置字典及其选项。</summary>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="IsTenant">租户是否可用，取值为Y或N。</param>
/// <param name="Options">候选项。</param>
public record GroupSeed(string Code, string Name, string IsTenant, OptionAttribute[] Options);

/// <summary>标记参与字典扫描的业务程序集。</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class DictionarySourceAttribute : Attribute;

/// <summary>内置字典定义和枚举映射。</summary>
public sealed class Dictionaries : ISqlSugarEntitySeedData<GroupSeed>
{
    /// <summary>字典与枚举类型的映射。</summary>
    public static readonly IReadOnlyDictionary<string, OptionAttribute[]> Enums =
        AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && (a == typeof(Dictionaries).Assembly || a.IsDefined(typeof(DictionarySourceAttribute))))
            .SelectMany(a => a.GetTypes()).Where(t => t.IsEnum && t.IsDefined(typeof(DictEnumAttribute)))
            .ToDictionary(t => t.GetCustomAttribute<DictEnumAttribute>()!.Code,
                t => t.GetFields(BindingFlags.Public | BindingFlags.Static)
                    .Select(f => f.GetCustomAttribute<OptionAttribute>() ??
                        new OptionAttribute(f.GetRawConstantValue()!.ToString()!, f.Name, f.Name, "")).ToArray());

    internal static readonly OptionAttribute[] StorageProviders =
    [
        new("LOCAL", "本地存储", "Local storage", ""),
        new("OSS", "阿里云 OSS", "Alibaba Cloud OSS", ""),
        new("MINIO", "MinIO", "MinIO", ""),
        new("S3", "Amazon S3", "Amazon S3", ""),
        new("TENCENT_COS", "腾讯云 COS", "Tencent Cloud COS", ""),
    ];

    /// <summary>内置字典分组。</summary>
    public static readonly GroupSeed[] Groups =
    [
        new("common_status", "启停状态", "N", Enums["common_status"]),
        new("yes_no", "是否标记", "N", Enums["yes_no"]),
        new("gender", "性别", "N", Enums["gender"]),
        new("currency", "币种", "N", [
            new("CNY", "人民币", "Chinese yuan", ""),
            new("USD", "美元", "US dollar", ""),
            new("EUR", "欧元", "Euro", ""),
            new("HKD", "港币", "Hong Kong dollar", ""),
        ]),
        new("org_type", "组织类型", "Y", [
            new("101", "集团", "Group", "primary"),
            new("201", "公司", "Company", "success"),
            new("301", "部门", "Department", "info"),
            new("401", "区域", "Region", "warning"),
            new("501", "组", "Team", ""),
        ]),
        new("employee_status", "员工状态", "Y", [
            new("ACTIVE", "在职", "Active", "success"),
            new("PROBATION", "试用", "Probation", "warning"),
            new("RESIGNED", "离职", "Resigned", "info"),
        ]),
        new("employment_type", "用工性质", "Y", [
            new("FULL_TIME", "全职", "Full-time", "primary"),
            new("INTERN", "实习", "Intern", "info"),
            new("CONTRACTOR", "外包", "Contractor", "warning"),
        ]),
        new("data_scope", "数据范围", "N", Enums["data_scope"]),
        new("oa_process_category", "审批分类", "Y", []),
        new("notice_type", "公告分类", "Y", [
            new("ADMIN", "行政通知", "Administration", "primary"),
            new("POLICY", "制度宣贯", "Policy", "warning"),
            new("HOLIDAY", "放假安排", "Holiday", "success"),
        ]),
        new("notice_priority", "紧急程度", "Y", [
            new("NORMAL", "普通", "Normal", "info"),
            new("IMPORTANT", "重要", "Important", "warning"),
            new("URGENT", "紧急", "Urgent", "danger"),
        ]),
        new("file_visibility", "文件可见范围", "N", Enums["file_visibility"]),
        new("notice_audience", "公告受众类型", "N", Enums["notice_audience"]),
        new("log_source", "日志来源", "N", Enums["log_source"]),
        new("log_type", "日志类型", "N", Enums["log_type"]),
        new("log_level", "日志级别", "N", Enums["log_level"]),
        new("access_realm", "所属空间", "N", Enums["access_realm"]),
        new("log_result", "日志结果", "N", Enums["log_result"]),
        new("notice_content_format", "公告正文格式", "N", Enums["notice_content_format"]),
        new("expiry_channel", "到期提醒渠道", "N", Enums["expiry_channel"]),
        new("open_record_mode", "开放接口记录模式", "N", Enums["open_record_mode"]),
        new("oa_delivery_state", "审批回调投递状态", "N", Enums["oa_delivery_state"]),
        new("oa_hook_event", "审批回调事件", "N", Enums["oa_hook_event"]),
        new("lock_state", "账号锁定状态", "N", Enums["lock_state"]),
        new("report_aggregate", "报表聚合函数", "N", Enums["report_aggregate"]),
        new("report_sort_direction", "报表排序方向", "N", Enums["report_sort_direction"]),
        new("notice_status", "公告状态", "N", Enums["notice_status"]),
        new("file_state", "文件状态", "N", Enums["file_state"]),
        new("notice_publish_mode", "公告发布模式", "N", Enums["notice_publish_mode"]),
        new("receipt_mode", "公告回执方式", "N", Enums["receipt_mode"]),
        new("tenant_type", "租户隔离类型", "N", Enums["tenant_type"]),
        new("tenant_status", "租户状态", "N", Enums["tenant_status"]),
        new("db_type", "数据库类型", "N", Enums["db_type"]),
        new("storage_provider", "对象存储引擎", "N", StorageProviders),
        new("notify_channel", "通知渠道", "N", [
            new("INBOX", "站内消息", "Inbox", ""),
            new("EMAIL", "邮件", "Email", ""),
            new("DINGTALK", "钉钉机器人", "DingTalk bot", ""),
            new("WECOM", "企业微信", "WeCom", ""),
        ]),
        new("notify_delivery_state", "消息投递状态", "N", Enums["notify_delivery_state"]),
        new("codegen_control_type", "表单控件类型", "N", [
            new("Input", "输入框", "Input", ""),
            new("DictSelector", "字典选择器", "Dictionary", ""),
            new("TreeSelector", "树选择器", "Tree", ""),
            new("InputNumber", "数字框", "Number", ""),
            new("DatePicker", "日期选择", "Date", ""),
            new("TextArea", "文本域", "Text area", ""),
            new("Switch", "开关", "Switch", ""),
            new("Upload", "上传", "Upload", ""),
            new("Editor", "富文本", "Rich text", ""),
        ]),
        new("codegen_query_type", "查询方式", "N", [
            new("EQ", "等于", "Equals", ""),
            new("LIKE", "模糊", "Like", ""),
            new("GT", "大于", "Greater than", ""),
            new("LT", "小于", "Less than", ""),
            new("GTE", "大于等于", "Greater than or equal", ""),
            new("LTE", "小于等于", "Less than or equal", ""),
            new("NEQ", "不等于", "Not equal", ""),
            new("NOT_NULL", "不为空", "Not null", ""),
            new("RANGE", "范围", "Range", ""),
        ]),
        new("print_mode", "打印模式", "N", [
            new("OFF", "不打印", "Off", ""),
            new("CUSTOM", "绑定打印模板", "Custom template", ""),
        ]),
        new("menu_scope", "菜单适用范围", "N", Enums["menu_scope"]),
        new("menu_type", "菜单类型", "N", Enums["menu_type"]),
        new("menu_open_mode", "菜单打开方式", "N", Enums["menu_open_mode"]),
        new("dict_tag_type", "字典标签样式", "N", Enums["dict_tag_type"]),
        new("tenant_expiry_bucket", "企业到期筛选", "N", Enums["tenant_expiry_bucket"]),
        new("language_direction", "语言书写方向", "N", Enums["language_direction"]),
        new("parameter_value_type", "参数值类型", "N", Enums["parameter_value_type"]),
        new("auth_provider_type", "外部认证源类型", "N", Enums["auth_provider_type"]),
        new("translation_target", "翻译对象", "N", Enums["translation_target"]),
        new("region_level", "行政区划层级", "N", Enums["region_level"]),
        new("region_sync_level", "行政区划同步层级", "N", Enums["region_sync_level"]),
        new("region_sync_scope", "行政区划同步范围", "N", Enums["region_sync_scope"]),
        new("import_mode", "批量导入模式", "N", Enums["import_mode"]),
        new("oa_binding_mode", "审批流程绑定方式", "N", Enums["oa_binding_mode"]),
        new("oa_node_type", "审批节点类型", "N", Enums["oa_node_type"]),
        new("oa_selector_type", "审批选人方式", "N", Enums["oa_selector_type"]),
        new("oa_chain_end", "主管链终止条件", "N", Enums["oa_chain_end"]),
        new("oa_empty_policy", "审批人为空时的处理方式", "N", Enums["oa_empty_policy"]),
        new("oa_approval_mode", "多人审批方式", "N", Enums["oa_approval_mode"]),
        new("oa_field_access", "审批字段权限", "N", Enums["oa_field_access"]),
        new("oa_self_policy", "发起人自审策略", "N", Enums["oa_self_policy"]),
        new("oa_resubmit_mode", "审批退回重提方式", "N", Enums["oa_resubmit_mode"]),
        new("oa_timeout_action", "审批超时动作", "N", Enums["oa_timeout_action"]),
        new("oa_escalate_to", "审批超时升级对象", "N", Enums["oa_escalate_to"]),
        new("oa_sub_mode", "子流程执行方式", "N", Enums["oa_sub_mode"]),
        new("oa_step_action", "审批节点操作", "N", Enums["oa_step_action"]),
        new("oa_condition_source", "审批条件来源", "N", Enums["oa_condition_source"]),
        new("oa_condition_operator", "审批条件运算符", "N", Enums["oa_condition_operator"]),
        new("oa_intervention_action", "审批干预操作", "N", Enums["oa_intervention_action"]),
        new("oa_task_state", "审批任务状态", "N", Enums["oa_task_state"]),
        new("oa_instance_state", "审批实例状态", "N", Enums["oa_instance_state"]),
        new("oa_cc_unread", "审批抄送阅读状态", "N", Enums["oa_cc_unread"]),
        new("notify_category", "通知分类", "N", Enums["notify_category"]),
        new("notify_business_type", "通知业务类型", "N", Enums["notify_business_type"]),
        new("task_schedule_mode", "任务调度方式", "N", Enums["task_schedule_mode"]),
        new("task_misfire_policy", "任务错过执行策略", "N", Enums["task_misfire_policy"]),
        new("task_trigger_type", "任务触发方式", "N", Enums["task_trigger_type"]),
        new("task_result", "任务执行结果", "N", Enums["task_result"]),
        new("codegen_template_category", "代码生成模板类型", "N", Enums["codegen_template_category"]),
        new("form_field_kind", "表单字段类型", "N", Enums["form_field_kind"]),
        new("print_paper_size", "打印纸张规格", "N", Enums["print_paper_size"]),
        new("print_orientation", "打印方向", "N", Enums["print_orientation"]),
    ];

    /// <summary>枚举内置字典类型与候选值。</summary>
    public IEnumerable<GroupSeed> HasData() => Groups.Concat(Enums
        .Where(e => !Groups.Any(g => g.Code == e.Key))
        .Select(e => new GroupSeed(e.Key, e.Key, "N", e.Value)));
}

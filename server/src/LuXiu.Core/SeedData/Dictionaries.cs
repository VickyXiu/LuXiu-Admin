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
    ];

    /// <summary>枚举内置字典类型与候选值。</summary>
    public IEnumerable<GroupSeed> HasData() => Groups.Concat(Enums
        .Where(e => !Groups.Any(g => g.Code == e.Key))
        .Select(e => new GroupSeed(e.Key, e.Key, "N", e.Value)));
}

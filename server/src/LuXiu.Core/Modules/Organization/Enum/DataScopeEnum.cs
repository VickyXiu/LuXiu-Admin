namespace LuXiu.Core;

/// <summary>角色数据可见范围。</summary>
[DictEnum("data_scope")]
public enum DataScopeEnum
{
    /// <summary>全部数据。</summary>
    [Option("1", "全部数据", "All", "")] All = 1,
    /// <summary>本组织及以下。</summary>
    [Option("2", "本组织及以下", "Organization and descendants", "")] Departmentanddescendants = 2,
    /// <summary>仅本组织。</summary>
    [Option("3", "仅本组织", "Organization", "")] Department = 3,
    /// <summary>仅本人。</summary>
    [Option("4", "仅本人", "Self", "")] Self = 4,
    /// <summary>自定义组织。</summary>
    [Option("5", "自定义组织", "Custom organizations", "")] Customdepartments = 5,
}

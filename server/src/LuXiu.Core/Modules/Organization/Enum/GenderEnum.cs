namespace LuXiu.Core;

/// <summary>员工性别。</summary>
[DictEnum("gender")]
public enum GenderEnum
{
    /// <summary>男。</summary>
    [Option("1", "男", "Male", "primary")] Male = 1,
    /// <summary>女。</summary>
    [Option("2", "女", "Female", "danger")] Female = 2,
    /// <summary>未知。</summary>
    [Option("0", "未知", "Unknown", "info")] Unknown = 0,
}

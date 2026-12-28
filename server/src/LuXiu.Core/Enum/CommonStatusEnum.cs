namespace LuXiu.Core;

/// <summary>通用启停状态。</summary>
[DictEnum("common_status")]
public enum CommonStatusEnum
{
    /// <summary>启用。</summary>
    [Option("1", "启用", "Enabled", "success")] Enabled = 1,
    /// <summary>停用。</summary>
    [Option("2", "停用", "Disabled", "danger")] Disabled = 2,
}

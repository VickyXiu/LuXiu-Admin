namespace LuXiu.Application;

/// <summary>公告回执方式。</summary>
[DictEnum("receipt_mode")]
public enum ReceiptModeEnum
{
    /// <summary>无需回执。</summary>
    [Option("NONE", "无需回执", "None", "")] None,
    /// <summary>打开自动回执。</summary>
    [Option("AUTO", "打开自动回执", "Automatic", "")] Automatic,
    /// <summary>手动确认回执。</summary>
    [Option("MANUAL", "手动确认回执", "Manual confirmation", "")] Manualconfirmation,
}

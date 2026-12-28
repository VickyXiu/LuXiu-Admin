namespace LuXiu.Core;

/// <summary>是否标记。</summary>
[DictEnum("yes_no")]
public enum YesNoEnum
{
    /// <summary>是。</summary>
    [Option("1", "是", "Yes", "success")] Yes = 1,
    /// <summary>否。</summary>
    [Option("2", "否", "No", "info")] No = 2,
}

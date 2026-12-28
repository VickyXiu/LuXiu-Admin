namespace LuXiu.Core;

/// <summary>枚举选项的字典值、双语标签和样式。</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class OptionAttribute(string value, string label, string english, string tag) : Attribute
{
    /// <summary>值。</summary>
    public string Value => value;
    /// <summary>显示标签。</summary>
    public string Label => label;
    /// <summary>英文文本。</summary>
    public string English => english;
    /// <summary>显示标签样式。</summary>
    public string Tag => tag;
}

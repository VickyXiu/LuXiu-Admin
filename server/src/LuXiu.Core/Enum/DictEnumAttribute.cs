namespace LuXiu.Core;

/// <summary>标记自动映射为只读字典的枚举。</summary>
[AttributeUsage(AttributeTargets.Enum)]
public sealed class DictEnumAttribute(string code) : Attribute
{
    /// <summary>业务编码。</summary>
    public string Code => code;
}

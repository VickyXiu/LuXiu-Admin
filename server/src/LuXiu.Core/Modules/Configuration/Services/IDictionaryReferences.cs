namespace LuXiu.Core;

/// <summary>业务模块在变更字典项前检查实际引用。</summary>
public interface IDictionaryReferences
{
    /// <summary>检查指定租户的业务记录。</summary>
    bool InUse(Store store, string code, string value);
}

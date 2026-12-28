namespace LuXiu.Core;

/// <summary>删除租户文件前在同一事务中检查业务引用。</summary>
public interface IFileReference
{
    /// <summary>判断是否仍有业务记录使用该文件。</summary>
    bool InUse(Store store, long fileId);
}

namespace LuXiu.Core;

/// <summary>支持软删除过滤的实体。</summary>
public interface ISoftDelete
{
    /// <summary>是否已软删除。</summary>
    bool IsDeleted { get; set; }
}

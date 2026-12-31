namespace LuXiu.Core;

/// <summary>业务记录随组织归属变更的事务内扩展点。</summary>
public interface IOrganizationLink
{
    /// <summary>迁移组织资源。未指定账号时合并整个组织。</summary>
    void Move(Store store, long source, long target, long? userId);
}

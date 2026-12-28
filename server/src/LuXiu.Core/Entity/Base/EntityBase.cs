namespace LuXiu.Core;

/// <summary>带操作主体、时间、软删除和乐观锁的实体基类。</summary>
public abstract class EntityBase : EntityBaseId, ISoftDelete
{
    /// <summary>创建时间。</summary>
    [SugarColumn(ColumnName = "created_at")]
    public DateTime CreatedAt { get; set; }
    /// <summary>创建主体标识。</summary>
    [SugarColumn(ColumnName = "created_by")]
    public long CreatedBy { get; set; }
    /// <summary>创建主体类型，USER、OPEN_API或SYSTEM，仅由服务端填写。</summary>
    [SugarColumn(ColumnName = "created_by_type", Length = 16, DefaultValue = ActorTypes.User, IsOnlyIgnoreUpdate = true)]
    public string CreatedByType { get; set; } = ActorTypes.User;
    /// <summary>创建主体名称。</summary>
    [SugarColumn(ColumnName = "created_by_name", Length = 64)]
    public string CreatedByName { get; set; } = "";
    /// <summary>最近更新时间。</summary>
    [SugarColumn(ColumnName = "updated_at")]
    public DateTime UpdatedAt { get; set; }
    /// <summary>最近更新主体标识。</summary>
    [SugarColumn(ColumnName = "updated_by")]
    public long UpdatedBy { get; set; }
    /// <summary>最近更新主体类型，USER、OPEN_API或SYSTEM，仅由服务端填写。</summary>
    [SugarColumn(ColumnName = "updated_by_type", Length = 16, DefaultValue = ActorTypes.User)]
    public string UpdatedByType { get; set; } = ActorTypes.User;
    /// <summary>最近更新主体名称。</summary>
    [SugarColumn(ColumnName = "updated_by_name", Length = 64)]
    public string UpdatedByName { get; set; } = "";
    /// <summary>是否已软删除。</summary>
    [SugarColumn(ColumnName = "is_deleted")]
    public bool IsDeleted { get; set; }
    /// <summary>乐观锁版本号。</summary>
    [SugarColumn(ColumnName = "version")]
    public int Version { get; set; }
}

namespace LuXiu.Core;

/// <summary>审计主体类型常量。</summary>
public static class ActorTypes
{
    /// <summary>用户审计主体类型。</summary>
    public const string User = "USER";
    /// <summary>开放应用审计主体类型。</summary>
    public const string OpenApi = "OPEN_API";
    /// <summary>系统审计主体类型。</summary>
    public const string System = "SYSTEM";
}

/// <summary>写入审计记录的用户、开放应用或系统主体。</summary>
/// <param name="Id">审计主体标识。</param>
/// <param name="Name">审计主体名称。</param>
/// <param name="ActorType">审计主体类型。</param>
public sealed record Actor(long Id, string Name, string ActorType = ActorTypes.User)
{
    /// <summary>审计主体类型。</summary>
    public string ActorType { get; } = ActorType is ActorTypes.User or ActorTypes.OpenApi or ActorTypes.System
        ? ActorType : throw new ArgumentOutOfRangeException(nameof(ActorType));

    /// <summary>系统任务使用的审计主体。</summary>
    public static Actor System { get; } = new(0, "系统", ActorTypes.System);

    /// <summary>填充创建及最近更新主体。</summary>
    public void StampCreation(EntityBase row)
    {
        row.CreatedBy = Id;
        row.CreatedByType = ActorType;
        row.CreatedByName = Name;
        StampUpdate(row);
    }

    internal void StampUpdate(EntityBase row)
    {
        row.UpdatedBy = Id;
        row.UpdatedByType = ActorType;
        row.UpdatedByName = Name;
    }
}

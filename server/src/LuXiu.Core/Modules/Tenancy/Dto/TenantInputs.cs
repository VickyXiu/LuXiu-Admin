/// <summary>管理端快捷启停，必须提交读取时的版本。</summary>
/// <param name="Status">1 启用，2 停用。</param>
/// <param name="Version">当前记录版本。</param>
public record StatusChange(
    [property: System.Text.Json.Serialization.JsonRequired] int Status,
    [property: System.Text.Json.Serialization.JsonRequired] int Version);

/// <summary>租户启停与版本条件。</summary>
/// <param name="Status">状态。</param>
/// <param name="Version">乐观锁版本号。</param>
public record SetStatus(int Status, int? Version);

/// <summary>租户到期时间与续期版本条件。</summary>
/// <param name="ExpireTime">到期时间。</param>
/// <param name="Version">乐观锁版本号。</param>
public record Renewal(DateTimeOffset? ExpireTime, int? Version);

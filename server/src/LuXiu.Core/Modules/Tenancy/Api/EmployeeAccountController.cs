/// <summary>管理账号头像和在线终端。</summary>
[Tags("UserAccounts")]
[Route("api/v1/users/{id:long}")]
public sealed class EmployeeAccountController(UserService users, ProfileService profiles, EmployeeSessionService sessions) : Api
{
    /// <summary>读取账号头像。</summary>
    [HttpGet("avatar"), RequirePermission("user.view")]
    [ProducesResponseType<FileStreamResult>(200)]
    public async Task<FileStreamResult> Read(long id, CancellationToken token)
    {
        var (stream, mime) = await profiles.EmployeeAvatar(users.Get(id), token);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, no-store";
        return File(stream, mime);
    }

    /// <summary>更新账号头像。</summary>
    [HttpPost("avatar"), RequirePermission("user.manage"), Consumes("multipart/form-data"), RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<Result<AvatarResult>> Upload(long id, [FromForm] AvatarInput input, CancellationToken token)
        => Send(await profiles.Upload(input.File, token, users.Mutable(id)));

    /// <summary>清除账号头像。</summary>
    [HttpDelete("avatar"), RequirePermission("user.manage")]
    public Result<bool> Clear(long id) { profiles.Clear(users.Mutable(id)); return Done(); }

    /// <summary>查询数据范围内账号的在线终端。</summary>
    [HttpGet("sessions"), RequirePermission("user.sessions")]
    public Result<OnlineUser[]> Sessions(long id) => Send(sessions.List(id));

    /// <summary>下线指定终端或全部终端。</summary>
    [HttpDelete("sessions"), HttpDelete("sessions/{sid}"), RequirePermission("user.sessions")]
    public Result<bool> Disconnect(long id, string? sid = null) => Send(sessions.Disconnect(id, sid));
    /// <summary>按组织查询数据范围内的账号在线会话。</summary>
    [HttpGet("/api/v1/users/sessions"), RequirePermission("user.sessions")]
    public Result<Page<OnlineUser>> Department([FromQuery] Query query, long? orgId) => Send(sessions.Department(query, orgId));
}

/// <summary>管理账号头像和在线终端。</summary>
[Tags("UserAccounts")]
[Route("api/v1/users/{id:long}")]
public sealed class EmployeeAccountController(Users users, Profiles profiles, OnlineUsers online, Parameters parameters, Access access) : Api
{
    /// <summary>读取账号头像。</summary>
    [HttpGet("avatar"), RequirePermission("user.view")]
    public FileStreamResult Read(long id)
    {
        var avatar = users.Get(id).Avatar;
        if (!avatar.StartsWith("/api/v1/account/avatar/", StringComparison.Ordinal) ||
            !long.TryParse(avatar.Split('/').Last(), out var file)) throw Fault.Missing();
        var (stream, mime) = profiles.Avatar(file, access.Current);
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

    private User Target(long id, bool individual)
    {
        var mode = parameters.Policy("auth.session_admin");
        if (mode == "SELF" || individual && mode != "BOTH") throw new Fault(ErrorCodes.SessionPolicyDenied);
        return users.Get(id, "user.sessions");
    }

    /// <summary>查询数据范围内账号的在线终端。</summary>
    [HttpGet("sessions"), RequirePermission("user.sessions")]
    public Result<OnlineUser[]> Sessions(long id) =>
        Send(online.Employee(id == access.User.Id ? access.User : Target(id, true)));

    /// <summary>下线指定终端或全部终端。</summary>
    [HttpDelete("sessions"), HttpDelete("sessions/{sid}"), RequirePermission("user.sessions")]
    public Result<bool> Disconnect(long id, string? sid = null)
    {
        online.Disconnect(Target(id, sid != null), sid);
        return Done();
    }
    /// <summary>按组织查询数据范围内的账号在线会话。</summary>
    [HttpGet("/api/v1/users/sessions"), RequirePermission("user.sessions")]
    public Result<Page<OnlineUser>> Department([FromQuery] Query query, long? orgId)
    {
        if (parameters.Policy("auth.session_admin") != "BOTH") throw new Fault(ErrorCodes.SessionPolicyDenied);
        return Send(online.Department(users, query, orgId));
    }
}

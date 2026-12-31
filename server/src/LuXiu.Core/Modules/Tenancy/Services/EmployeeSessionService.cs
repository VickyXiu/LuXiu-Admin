namespace LuXiu.Core;

/// <summary>依据当前域的会话管理策略核准本人、账号及组织会话操作。</summary>
public sealed class EmployeeSessionService(Access access, UserService users, ParameterService parameters, OnlineUserService online)
{
    private User Target(long id, bool individual)
    {
        var mode = parameters.Policy("auth.session_admin");
        if (mode == "SELF" || individual && mode != "BOTH") throw new Fault(ErrorCodes.SessionPolicyDenied);
        return users.Get(id, "user.sessions");
    }

    internal OnlineUser[] List(long id) => online.Employee(id == access.User.Id ? access.User : Target(id, true));

    internal bool Disconnect(long id, string? sid)
    {
        online.Disconnect(Target(id, sid != null), sid);
        return true;
    }

    internal Page<OnlineUser> Department(Query query, long? orgId)
    {
        if (parameters.Policy("auth.session_admin") != "BOTH") throw new Fault(ErrorCodes.SessionPolicyDenied);
        return online.Department(users, query, orgId);
    }
}

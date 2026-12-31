namespace LuXiu.Core;

/// <summary>维护账号时按当前域的凭证投递策略返回临时口令或邮件状态。</summary>
public sealed class UserCredentialService(Access access, UserService users, ParameterService parameters, AccountLinkService links)
{
    internal async Task<User> Create(UserInput input, bool english, CancellationToken ct)
    {
        var user = users.Save(null, input);
        if (user.InitialPassword != null)
        {
            user.Delivery = await Deliver(user, english, ct);
            if (user.Delivery != "MANUAL") user.InitialPassword = null;
        }
        return user;
    }

    private async Task<string> Deliver(User user, bool english, CancellationToken ct)
    {
        if (access.IsSystem || user.Email.Length == 0 || parameters.Policy("auth.credential_delivery") != "EMAIL") return "MANUAL";
        try
        {
            await links.Send(access.Current, user, user.Email, true, english, ct, temporary: true);
            return "EMAIL_PENDING";
        }
        catch (Fault fault) when (fault.Code == ErrorCodes.MailUnavailable) { return "EMAIL_FAILED"; }
    }

    internal async Task<Temporary> Reset(long id, ResetInput? input, bool english, CancellationToken ct)
    {
        var result = users.Reset(id, input);
        if (result.TemporaryPassword == null) return result;
        var saved = access.Current.Get<User>(id);
        var delivery = saved.EmailVerified ? await Deliver(saved, english, ct) : "MANUAL";
        return new Temporary(delivery == "MANUAL" ? result.TemporaryPassword : null) { Delivery = delivery };
    }
}

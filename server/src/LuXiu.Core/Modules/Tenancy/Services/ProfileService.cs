namespace LuXiu.Core;

/// <summary>按当前生效用户的实际归属维护个人资料和头像。</summary>
public sealed class ProfileService(Database db, Access access, AuthService auth, FileService files)
{
    private Store Home => db.For(access.User.TenantId);

    /// <summary>仅本人资料接口返回未掩码联系电话。</summary>
    public MeInfo Profile() => auth.Me() with { Phone = access.User.Phone };

    /// <summary>保存本人资料。</summary>
    public MeInfo Update(ProfileInput input)
    {
        ProfileRules.Apply(access.User, input);
        Home.Save(access.User, access.User.Version);
        return Profile();
    }

    /// <summary>保存图片并更新用户，更新失败时回收新对象。</summary>
    public async Task<AvatarResult> Upload(IFormFile file, CancellationToken token, User? target = null)
    {
        await CheckImage(file, token);
        var user = target ?? access.User;
        var store = target == null ? Home : access.Current;
        var row = await files.SaveObject(store, file, "AVATAR", user.Id.ToString(), token);
        var old = user.Avatar;
        user.Avatar = "/api/v1/account/avatar/" + row.Id;
        try { store.Save(user, user.Version); }
        catch
        {
            files.RemoveObject(store, row.Id);
            throw;
        }
        RemoveOld(store, user, old);
        return new(user.Avatar, row.Id);
    }

    /// <summary>仅可读取归属租户中仍有效的头像。</summary>
    public async Task<(Stream Stream, string Mime)> Avatar(long fileId, CancellationToken token, Store? source = null)
    {
        var store = source ?? Home;
        var url = "/api/v1/account/avatar/" + fileId;
        var row = store.Get<FileObject>(fileId);
        if (row.BizType != "AVATAR" || !long.TryParse(row.BizId, out var uid) ||
            !store.Rows<User>().Any(u => u.Id == uid && u.Avatar == url)) throw Fault.Missing();
        return ((await files.Open(store, row, token)).Stream, row.ContentType);
    }
    internal static async Task CheckImage(IFormFile file, CancellationToken token, int limit = 2 * 1024 * 1024)
    {
        FileService.Check(file, limit);
        using (var stream = file.OpenReadStream())
        {
            var header = new byte[12];
            if (await stream.ReadAtLeastAsync(header, 12, false, token) != 12) throw new Fault(ErrorCodes.AvatarInvalid);
            ProfileRules.CheckAvatar(file.ContentType, header);
        }
    }

    private void RemoveOld(Store store, User user, string old)
    {
        if (old.StartsWith("/api/v1/account/avatar/", StringComparison.Ordinal) && long.TryParse(old.Split('/').Last(), out var id)
            && store.Rows<FileObject>().Any(f => f.Id == id && f.BizType == "AVATAR" && f.BizId == user.Id.ToString()))
            files.RemoveObject(store, id);
    }

    /// <summary>清除头像。</summary>
    public void Clear(User? target = null)
    {
        var user = target ?? access.User;
        var store = target == null ? Home : access.Current;
        var old = user.Avatar;
        user.Avatar = "";
        store.Save(user, user.Version);
        RemoveOld(store, user, old);
    }

    internal Task<(Stream Stream, string ContentType)> EmployeeAvatar(User user, CancellationToken token)
    {
        var avatar = user.Avatar;
        if (!avatar.StartsWith("/api/v1/account/avatar/", StringComparison.Ordinal) ||
            !long.TryParse(avatar.Split('/').Last(), out var file)) throw Fault.Missing();
        return Avatar(file, token, access.Current);
    }
}

namespace LuXiu.Core;

/// <summary>当前账号的可编辑资料。</summary>
public record ProfileInput(string RealName, string? NickName, string? Phone, string? Email)
{
    /// <summary>性别，不传保留。</summary>
    public int? Gender { get; init; }
}

/// <summary>上传头像的图片文件。</summary>
public record AvatarInput(IFormFile File);

/// <summary>头像安全读取地址与文件标识。</summary>
public record AvatarResult(string AvatarUrl, long FileId)
{
    /// <summary>与用户资料相同的头像地址。</summary>
    public string Avatar => AvatarUrl;
}

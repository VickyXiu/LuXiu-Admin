namespace LuXiu.Core;

// Only pass public metadata, never raw input, credentials or provider error text.
/// <summary>带语义错误码和详情的业务异常。</summary>
public sealed class Fault : Exception
{
    /// <summary>HTTP错误状态码。</summary>
    public int Status { get; private init; }
    /// <summary>语义错误码。</summary>
    public string Code { get; }
    /// <summary>错误详情与本地化参数。</summary>
    public IReadOnlyDictionary<string, object> Details { get; }

    /// <summary>按语义错误码和插值参数构造业务异常。</summary>
    public Fault(string code, params (string Name, object Value)[] details) : base(code)
    {
        Code = code;
        Status = ErrorCatalog.All[code].Status;
        Details = details.ToDictionary(x => x.Name, x => x.Value, StringComparer.Ordinal);
    }

    /// <summary>创建无权访问异常。</summary>
    public static Fault Denied() => new(ErrorCodes.Forbidden);
    /// <summary>创建未通过身份验证异常。</summary>
    public static Fault Login() => new(ErrorCodes.Unauthorized);
    /// <summary>创建资源不存在异常。</summary>
    public static Fault Missing() => new(ErrorCodes.NotFound);
    /// <summary>创建并发版本冲突异常。</summary>
    public static Fault Conflict() => new(ErrorCodes.VersionConflict);
    /// <summary>创建重复数据异常。</summary>
    public static Fault Duplicate() => new(ErrorCodes.Duplicate);

    /// <summary>创建对应 HTTP 状态的异常。</summary>
    public static Fault Http(int status) => new(status switch
    {
        401 => ErrorCodes.Unauthorized,
        403 => ErrorCodes.Forbidden,
        404 => ErrorCodes.EndpointNotFound,
        405 => ErrorCodes.MethodNotAllowed,
        415 => ErrorCodes.UnsupportedMediaType,
        429 => ErrorCodes.TooManyRequests,
        >= 500 => ErrorCodes.InternalError,
        _ => ErrorCodes.RequestError
    }) { Status = status };
}

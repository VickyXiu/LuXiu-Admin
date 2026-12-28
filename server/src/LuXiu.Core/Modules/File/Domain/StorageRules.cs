namespace LuXiu.Core;

/// <summary>存储端点的地址与协议约束。</summary>
internal static class StorageRules
{
    internal static Uri Endpoint(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host) ||
            uri.UserInfo != "" || uri.Query != "" || uri.Fragment != "" || uri.AbsolutePath != "/" ||
            uri.Scheme != "https" && !(uri.Scheme == "http" && uri.Host is "127.0.0.1" or "localhost"))
            throw new Fault(ErrorCodes.StorageEndpointInvalid);
        return uri;
    }

}

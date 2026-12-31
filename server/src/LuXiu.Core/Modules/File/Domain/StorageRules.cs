namespace LuXiu.Core;

/// <summary>存储端点的地址与协议约束。</summary>
internal static class StorageRules
{
    internal static bool KnownProvider(string provider) => Dictionaries.StorageProviders.Any(p => p.Value == provider);

    internal static Uri CheckRemote(string endpoint, string bucket, string region)
    {
        if (bucket.Length == 0 || bucket[0] == '.' || bucket[^1] == '.' || bucket.Contains("..") ||
            bucket.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_' or '.')) ||
            region.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_')))
            throw new Fault(ErrorCodes.StorageProviderInvalid);
        return Endpoint(endpoint);
    }

    internal static Uri Endpoint(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host) ||
            uri.UserInfo != "" || uri.Query != "" || uri.Fragment != "" || uri.AbsolutePath != "/" ||
            uri.Scheme != "https" && !(uri.Scheme == "http" && uri.Host is "127.0.0.1" or "localhost"))
            throw new Fault(ErrorCodes.StorageEndpointInvalid);
        return uri;
    }
}

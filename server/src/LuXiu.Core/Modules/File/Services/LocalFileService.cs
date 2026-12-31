using System.Text.RegularExpressions;

namespace LuXiu.Core;

/// <summary>本地文件路径和目录检查。</summary>
public sealed class LocalFileService(IConfiguration configuration)
{
    private readonly string root = string.IsNullOrWhiteSpace(configuration["Files:Root"])
        ? Path.Combine(StoragePaths.Root(configuration), "files")
        : Path.GetFullPath(configuration["Files:Root"]!, AppContext.BaseDirectory);

    /// <summary>校验本地存储配置。</summary>
    public static string Validate(string value)
    {
        if (value.Length == 0) return "";
        if (value.Split('/').Any(p => !Regex.IsMatch(p, @"^[\p{L}\p{N}_-][\p{L}\p{N}_.-]*\z") || p.EndsWith('.') || p.Contains("..")))
            throw new Fault(ErrorCodes.StoragePathInvalid);
        return value;
    }

    private string DirectoryFor(string relative, bool create)
    {
        var current = root;
        if (create) Directory.CreateDirectory(current);
        foreach (var part in Validate(relative).Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            if (create) Directory.CreateDirectory(current);
            if (Directory.Exists(current) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new Fault(ErrorCodes.StoragePathInvalid);
        }
        return current;
    }

    /// <summary>解析受存储根目录约束的文件路径。</summary>
    public string Resolve(long tenant, string key, bool create = false)
    {
        var parts = CheckKey(tenant, key);
        var path = Path.Combine(DirectoryFor(string.Join('/', parts[..^1]), create), parts[^1]);
        if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw Fault.Missing();
        return path;
    }

    internal static string[] CheckKey(long tenant, string key)
    {
        var parts = Validate(key).Split('/');
        if (parts.Length < 2 || parts[0] != tenant.ToString() || !Guid.TryParseExact(parts[^1], "N", out _))
            throw new Fault(ErrorCodes.StoragePathInvalid);
        return parts;
    }

    /// <summary>检查存储目录可用性。</summary>
    public void Probe(string relative)
    {
        var dir = DirectoryFor(relative, true);
        using var stream = new FileStream(Path.Combine(dir, Guid.NewGuid().ToString("N")), FileMode.CreateNew,
            FileAccess.Write, FileShare.None, 4096, FileOptions.DeleteOnClose);
        stream.WriteByte(0);
    }
    internal void Purge(long tenant, DateTime now)
    {
        var folder = DirectoryFor($"{tenant}/_recycle", false);
        if (!Directory.Exists(folder)) return;
        foreach (var bucket in Directory.EnumerateDirectories(folder))
        {
            var leaf = Path.GetFileName(bucket);
            if (!long.TryParse(leaf, out var ticks) || ticks > now.Ticks) continue;
            var safe = DirectoryFor($"{tenant}/_recycle/{leaf}", false);
            foreach (var file in Directory.EnumerateFiles(safe))
            {
                var key = Path.GetFileName(file);
                if (Guid.TryParseExact(key, "N", out _)) File.Delete(Resolve(tenant, $"{tenant}/_recycle/{leaf}/{key}"));
            }
            if (!Directory.EnumerateFileSystemEntries(safe).Any()) Directory.Delete(safe);
        }
    }
}

using Microsoft.Data.Sqlite;

namespace LuXiu.Core;

/// <summary>统一以宿主输出目录解析数据目录、密钥环、本地文件和 SQLite 路径。</summary>
public static class StoragePaths
{
    /// <summary>使用配置指定的数据目录，绝对路径保持原位置。</summary>
    public static string Root(IConfiguration configuration)
    {
        var directory = configuration["Storage:Directory"];
        // 空覆盖沿用较低优先级文件的目录，避免切换密钥环。
        if (string.IsNullOrWhiteSpace(directory) && configuration is IConfigurationRoot root)
            directory = root.Providers.Reverse().Select(provider => provider.TryGet("Storage:Directory", out var path) ? path : null)
                .FirstOrDefault(path => !string.IsNullOrWhiteSpace(path));
        if (string.IsNullOrWhiteSpace(directory)) throw new InvalidOperationException("Missing Storage:Directory.");
        return Path.GetFullPath(directory, AppContext.BaseDirectory);
    }

    /// <summary>解析主库配置。仅 SQLite 支持留空自动创建数据库文件。</summary>
    public static string MainConnection(IConfiguration configuration, int dbType)
    {
        // 旧部署的完整连接串整体生效，避免混入新配置的默认账号或密码。
        var legacy = configuration.GetConnectionString("Main");
        if (!string.IsNullOrWhiteSpace(legacy))
            return dbType == 2 ? Sqlite(configuration, legacy) : legacy;

        var url = configuration["DataSource:Url"];
        if (dbType == 2) return Sqlite(configuration, url);
        if (string.IsNullOrWhiteSpace(url))
            throw new InvalidOperationException("外部主库必须配置 DataSource:Url。");

        // 由各驱动处理不同的字段名及密码中的分号、引号等特殊字符。
        System.Data.Common.DbConnectionStringBuilder options = dbType switch
        {
            0 => new MySqlConnector.MySqlConnectionStringBuilder(url),
            1 => new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(url),
            3 => new Oracle.ManagedDataAccess.Client.OracleConnectionStringBuilder(url),
            4 => new Npgsql.NpgsqlConnectionStringBuilder(url),
            _ => throw new Fault(ErrorCodes.TenantDbTypeInvalid)
        };
        var username = configuration["DataSource:Username"];
        if (!string.IsNullOrWhiteSpace(username))
        {
            options["User ID"] = username;
            options["Password"] = configuration["DataSource:Password"] ?? "";
        }
        return options.ConnectionString;
    }

    internal static string Sqlite(IConfiguration configuration, string? connection, string filename = "main.db")
    {
        var options = new SqliteConnectionStringBuilder("Pooling=False;Default Timeout=10;" + connection);
        var source = options.DataSource;
        // 内存数据库和 SQLite URI 由驱动解析，不作为本机文件名创建目录。
        if (options.Mode == SqliteOpenMode.Memory || source == ":memory:" ||
            source.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return options.ConnectionString;

        // 仅覆盖 Storage__Directory 的既有部署仍需使用该目录内的主库。
        options.DataSource = string.IsNullOrWhiteSpace(source) || source.Replace('\\', '/') == "data/main.db"
            ? Path.Combine(Root(configuration), filename)
            : Path.GetFullPath(source, AppContext.BaseDirectory);
        Directory.CreateDirectory(Path.GetDirectoryName(options.DataSource)!);
        return options.ConnectionString;
    }
}

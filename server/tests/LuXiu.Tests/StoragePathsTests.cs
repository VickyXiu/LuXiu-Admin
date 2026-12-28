using LuXiu.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Xunit;

public class StoragePathsTests
{
    [Theory]
    [InlineData(0, "Server=127.0.0.1;Port=3306;Database=sample;CharSet=utf8mb4;")]
    [InlineData(1, "Server=localhost,1433;Database=sample;Encrypt=True;TrustServerCertificate=False;")]
    [InlineData(3, "Data Source=127.0.0.1:1521/FREEPDB1;")]
    [InlineData(4, "Host=127.0.0.1;Port=5432;Database=sample;")]
    public void SeparateCredentialsRoundTripThroughDriver(int type, string url)
    {
        const string password = "p;ass='中'\"x";
        var config = new ConfigurationManager
        {
            ["DataSource:Url"] = url, ["DataSource:Username"] = "luxiu_app", ["DataSource:Password"] = password
        };
        var result = StoragePaths.MainConnection(config, type);
        System.Data.Common.DbConnectionStringBuilder parsed = type switch
        {
            0 => new MySqlConnector.MySqlConnectionStringBuilder(result),
            1 => new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(result),
            3 => new Oracle.ManagedDataAccess.Client.OracleConnectionStringBuilder(result),
            _ => new Npgsql.NpgsqlConnectionStringBuilder(result)
        };
        Assert.Equal("luxiu_app", parsed["User ID"]);
        Assert.Equal(password, parsed["Password"]);
    }

    [Fact]
    public void LegacyConnectionIsNeverMixedWithSplitCredentials()
    {
        const string legacy = "Server=localhost;Database=legacy;User ID=legacy;";
        var config = new ConfigurationManager
        {
            ["ConnectionStrings:Main"] = legacy,
            ["DataSource:Url"] = "Server=another;", ["DataSource:Username"] = "other", ["DataSource:Password"] = "other"
        };
        Assert.Equal(legacy, StoragePaths.MainConnection(config, 0));
    }

    [Fact]
    public void SqliteIgnoresInheritedCredentials()
    {
        var config = new ConfigurationManager
        {
            ["DataSource:Url"] = "Data Source=:memory:", ["DataSource:Username"] = "other", ["DataSource:Password"] = "other"
        };
        var parsed = new SqliteConnectionStringBuilder(StoragePaths.MainConnection(config, 2));
        Assert.Equal(":memory:", parsed.DataSource);
        Assert.Empty(parsed.Password);
    }

    [Fact]
    public void BlankValuesUseOutputDirectoryOnlyForSqlite()
    {
        var config = new ConfigurationManager();
        config.SetBasePath(AppContext.BaseDirectory).AddJsonFile("appsettings.json")
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Storage:Directory"] = "", ["ConnectionStrings:Main"] = "", ["DataSource:Url"] = "" });
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "data"), StoragePaths.Root(config));
        Assert.Throws<InvalidOperationException>(() => StoragePaths.MainConnection(config, 0));
        var directory = Directory.CreateTempSubdirectory("luxiu-config-");
        try
        {
            config["Storage:Directory"] = directory.FullName;
            foreach (var main in new[] { "", "  ", "Data Source=data/main.db" })
            {
                config["ConnectionStrings:Main"] = main;
                var options = new SqliteConnectionStringBuilder(StoragePaths.MainConnection(config, 2));
                Assert.Equal(Path.Combine(directory.FullName, "main.db"), options.DataSource);
            }
        }
        finally { directory.Delete(); }
    }

    [Fact]
    public void RelativeSqliteFileCreatesParentsAndKeepsExplicitOptions()
    {
        var folder = $"db-{Guid.NewGuid():N}";
        var config = new ConfigurationManager
        {
            ["Storage:Directory"] = "data",
            ["ConnectionStrings:Main"] = $"Data Source={folder}/sqlite/branch.db;Default Timeout=24;Pooling=True"
        };
        var root = Path.Combine(AppContext.BaseDirectory, folder);
        var parent = Path.Combine(root, "sqlite");
        try
        {
            var options = new SqliteConnectionStringBuilder(StoragePaths.MainConnection(config, 2));
            Assert.Equal(Path.Combine(parent, "branch.db"), options.DataSource);
            Assert.True(Directory.Exists(parent));
            Assert.Equal(24, options.DefaultTimeout);
            Assert.True(options.Pooling);
        }
        finally
        {
            if (Directory.Exists(parent)) Directory.Delete(parent);
            if (Directory.Exists(root)) Directory.Delete(root);
        }
    }
}

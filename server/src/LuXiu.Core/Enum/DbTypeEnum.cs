namespace LuXiu.Core;

/// <summary>租户数据库类型。</summary>
[DictEnum("db_type")]
public enum DbTypeEnum
{
    /// <summary>MySQL。</summary>
    [Option("0", "MySQL", "MySQL", "")] MySQL = 0,
    /// <summary>SQLServer。</summary>
    [Option("1", "SQLServer", "SQL Server", "")] SQLServer = 1,
    /// <summary>SQLite。</summary>
    [Option("2", "SQLite", "SQLite", "")] SQLite = 2,
    /// <summary>Oracle。</summary>
    [Option("3", "Oracle", "Oracle", "")] Oracle = 3,
    /// <summary>PostgreSQL。</summary>
    [Option("4", "PostgreSQL", "PostgreSQL", "")] PostgreSQL = 4,
}

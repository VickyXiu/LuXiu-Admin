using System.Text.RegularExpressions;

namespace LuXiu.Core;

// SQLite CodeFirst omits column defaults on CREATE and adds nullable columns on ALTER.
// Keep the normal SqlSugar mapping for reads, writes, indexes and all other columns.
internal sealed class AuditSqliteCodeFirst : SqliteCodeFirst
{
    private const string Definition = "varchar(16) DEFAULT '" + ActorTypes.User + "'";
    private static bool IsActorColumn(string name) => name is "created_by_type" or "updated_by_type";

    /// <summary>使用数据库默认值创建两个主体类型列。</summary>
    internal bool DifferentType(EntityInfo model, EntityColumnInfo column, DbColumnInfo actual)
    {
        var expected = EntityColumnToDbColumn(model, model.DbTableName, column);
        return !string.Equals(expected.DataType, actual.DataType, StringComparison.OrdinalIgnoreCase);
    }

    public override void NoExistLogic(EntityInfo entity)
    {
        // Build the table from a private copy so shared entity metadata stays intact.
        var model = Context.EntityMaintenance.GetEntityInfoNoCache(entity.Type);
        model.Columns.RemoveAll(c => IsActorColumn(c.DbColumnName));
        base.NoExistLogic(model);
        EnsureAuditColumns(entity);
    }

    /// <summary>在旧表上补齐缺失的审计主体列。</summary>
    public override void ExistLogic(EntityInfo entity)
    {
        EnsureAuditColumns(entity);
        var table = entity.DbTableName;
        var existing = Context.DbMaintenance.GetColumnInfosByTableName(table, false)
            .ToDictionary(c => c.DbColumnName, StringComparer.OrdinalIgnoreCase);
        var changed = new List<DbColumnInfo>();
        foreach (var column in entity.Columns.Where(c => !c.IsIgnore && !c.IsPrimarykey))
        {
            var name = column.DbColumnName ?? column.PropertyName;
            if (existing.TryGetValue(name, out var actual))
            {
                if (!EntitySchemaSync.Changed(Context, entity, column, actual)) continue;
                var update = EntityColumnToDbColumn(entity, table, column);
                if (update.DataType == actual.DataType) update.Length = Math.Max(update.Length, actual.Length);
                changed.Add(update);
            }
            else if (!column.IsNullable)
            {
                var info = EntityColumnToDbColumn(entity, table, column);
                var value = EntitySchemaSync.InitialValue(column);
                var literal = value is DateTime date ? date.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)
                    : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)!.Replace("'", "''");
                Context.Ado.ExecuteCommand($"ALTER TABLE [{table}] ADD COLUMN [{name}] {Declaration(info)} NOT NULL DEFAULT '{literal}'");
            }
        }
        if (changed.Count > 0) Rebuild(entity, changed);
        base.ExistLogic(entity);
    }

    private static string Declaration(DbColumnInfo info) =>
        info.Length > 0 && info.DataType.Contains("char", StringComparison.OrdinalIgnoreCase)
            ? $"{info.DataType}({info.Length})" : info.DataType;

    // SQLite 不支持 ALTER COLUMN。保留原表声明中的额外列、约束、默认值，以及数据库自建的索引和触发器。
    private void Rebuild(EntityInfo entity, List<DbColumnInfo> changes)
    {
        var table = entity.DbTableName;
        var sql = Context.Ado.GetString("SELECT sql FROM sqlite_master WHERE type='table' AND name=@table", new { table });
        var definition = sql[sql.IndexOf('(')..];
        var copy = Context.Ado.SqlQuery<string>("SELECT name FROM pragma_table_info(@table) ORDER BY cid", new { table })
            .ToDictionary(name => name, Quote, StringComparer.OrdinalIgnoreCase);
        List<SugarParameter> parameters = [];
        foreach (var column in changes)
        {
            var name = column.DbColumnName;
            var key = Regex.Escape(name);
            var pattern = new Regex($$"""(?<head>[(,]\s*(?:"{{key}}"|\[{{key}}\]|\x60{{key}}\x60|{{key}})\s+)\w+(?:\s*\([\d, ]+\))?(?:\s+(?:NOT\s+)?NULL)?""",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
            if (pattern.Matches(definition).Count != 1)
                throw EntitySchemaSync.Conflict(table, "column", name);
            var type = Declaration(column) + (column.IsNullable ? " NULL" : " NOT NULL");
            definition = pattern.Replace(definition, m => m.Groups["head"].Value + type, 1);
            if (column.IsNullable) continue;
            var member = entity.Columns.Single(c => (c.DbColumnName ?? c.PropertyName) == name);
            var parameter = "@initial" + parameters.Count;
            parameters.Add(new SugarParameter(parameter, EntitySchemaSync.InitialValue(member)));
            copy[name] = $"COALESCE({Quote(name)}, {parameter})";
        }
        var artifacts = Context.Ado.SqlQuery<string>(
            "SELECT sql FROM sqlite_master WHERE tbl_name=@table AND type IN ('index','trigger') AND sql IS NOT NULL", new { table });
        var temporary = Quote("sync_" + Guid.NewGuid().ToString("N"));
        var begin = Context.Ado.Transaction == null;
        if (begin) Context.Ado.BeginTran();
        try
        {
            Context.Ado.ExecuteCommand($"CREATE TABLE {temporary} {definition}");
            Context.Ado.ExecuteCommand($"INSERT INTO {temporary} ({string.Join(",", copy.Keys.Select(Quote))}) " +
                $"SELECT {string.Join(",", copy.Values)} FROM {Quote(table)}", parameters.ToArray());
            Context.Ado.ExecuteCommand($"DROP TABLE {Quote(table)}");
            Context.Ado.ExecuteCommand($"ALTER TABLE {temporary} RENAME TO {Quote(table)}");
            foreach (var statement in artifacts) Context.Ado.ExecuteCommand(statement);
            if (begin) Context.Ado.CommitTran();
        }
        catch
        {
            if (begin) Context.Ado.RollbackTran();
            throw;
        }

        static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";
    }

    private void EnsureAuditColumns(EntityInfo entity)
    {
        if (typeof(EntityBase).IsAssignableFrom(entity.Type))
        {
            var table = GetTableName(entity);
            var existing = Context.DbMaintenance.GetColumnInfosByTableName(table, false);
            foreach (var column in entity.Columns.Where(c => IsActorColumn(c.DbColumnName)))
                if (!existing.Any(c => c.DbColumnName == column.DbColumnName))
                    Context.Ado.ExecuteCommand($"ALTER TABLE [{table}] ADD COLUMN [{column.DbColumnName}] {Definition} NOT NULL");
        }
    }
}

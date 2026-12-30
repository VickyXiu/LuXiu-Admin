using System.Reflection;

namespace LuXiu.Core;

/// <summary>物理库以当前实体为准。只在有差异时调用 CodeFirst，不删除额外表或列。</summary>
public static class EntitySchemaSync
{
    /// <summary>检测或同步当前物理库的表、列和声明索引，检查模式不执行 DDL。</summary>
    public static void InitTable(Store store, bool apply, Action? checkpoint = null)
    {
        var plan = store.Plan ?? throw new InvalidOperationException("Missing schema plan.");
        var db = store.Db;
        using var connection = db.Ado.OpenAlways();
        var tables = db.DbMaintenance.GetTableInfoList(false).Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var type in plan.ExpectedTables(store.TenantId == 0))
        {
            checkpoint?.Invoke();
            var entity = db.EntityMaintenance.GetEntityInfo(type);
            var table = entity.DbTableName;
            if (!tables.Contains(table))
            {
                if (!apply) throw Conflict(table, "table", table);
                store.InitializeModels([type]);
                continue;
            }
            var physical = db.DbMaintenance.GetColumnInfosByTableName(table, false)
                .ToDictionary(c => c.DbColumnName, StringComparer.OrdinalIgnoreCase);
            var columns = entity.Columns.Where(c => !c.IsIgnore).ToArray();
            var changed = columns.Where(column => !physical.TryGetValue(column.DbColumnName ?? column.PropertyName, out var found)
                || Changed(db, entity, column, found)).ToArray();
            if (changed.Length > 0)
            {
                if (!apply) throw Conflict(table, "column", changed[0].DbColumnName ?? changed[0].PropertyName);
                store.InitializeModels([type]);
            }
            else if (db.CurrentConnectionConfig.DbType == DbType.MySql)
            {
                // 建表或变更结构时 CodeFirst 已写入注释。只有注释漂移时沿用物理列定义，
                // 避免按实体重建列而丢失数据库侧的默认值、额外宽度等属性。
                foreach (var column in columns)
                {
                    var name = column.DbColumnName ?? column.PropertyName;
                    var description = column.ColumnDescription;
                    if (string.IsNullOrWhiteSpace(description) || description == physical[name].ColumnDescription) continue;
                    if (!apply) throw Conflict(table, "columnComment", name);
                    db.DbMaintenance.AddColumnRemark(name, table, description);
                }
            }
            var declared = type.GetCustomAttributes<SugarIndexAttribute>(false).ToArray();
            if (declared.Length == 0) continue;
            // SQLite 的 PRAGMA index_list 第一列是序号，不能将它当成索引名称。
            var indexes = db.CurrentConnectionConfig.DbType switch
            {
                DbType.Sqlite => db.Ado.SqlQuery<string>("SELECT name FROM sqlite_master WHERE type='index' AND tbl_name=@table", new { table }),
                DbType.MySql => db.Ado.SqlQuery<string>("SELECT DISTINCT index_name FROM information_schema.statistics WHERE table_schema=DATABASE() AND table_name=@table", new { table }),
                _ => db.DbMaintenance.GetIndexList(table)
            };
            foreach (var index in declared.Where(i => !indexes.Contains(i.IndexName, StringComparer.OrdinalIgnoreCase)))
            {
                if (!apply) throw Conflict(table, "index", index.IndexName);
                // AddIndex 会再次使用提供程序的索引缓存。这里以本轮读取的物理目录为准，
                // 仅使用实体元数据和当前驱动的标识符转义，保留唯一性及复合索引的字段顺序。
                var sql = InstanceFactory.GetSqlBuilderWithContext(db);
                var names = index.IndexFields.Select(field =>
                {
                    var column = columns.Single(c => c.PropertyName == field.Key);
                    return sql.GetTranslationColumnName(column.DbColumnName ?? column.PropertyName)
                        + (field.Value == OrderByType.Desc ? " DESC" : " ASC");
                });
                var unique = index.IsUnique ? "UNIQUE " : "";
                db.Ado.ExecuteCommand($"CREATE {unique}INDEX {sql.GetTranslationColumnName(index.IndexName)} " +
                    $"ON {sql.GetTranslationTableName(table)} ({string.Join(", ", names)})");
            }
        }
    }

    internal static object InitialValue(EntityColumnInfo column)
    {
        if (!string.IsNullOrEmpty(column.DefaultValue)) return column.DefaultValue;
        var type = column.PropertyInfo.PropertyType;
        if (type == typeof(string)) return "";
        if (type == typeof(DateTime)) return DateTime.UnixEpoch;
        if (column.IsJson) return type.IsArray ? "[]" : "{}";
        return 0;
    }

    internal static Fault Conflict(string table, string kind, string name) =>
        new(ErrorCodes.MigrationConflict, ("table", table), ("kind", kind), ("name", name));

    internal static bool Changed(ISqlSugarClient db, EntityInfo model, EntityColumnInfo column, DbColumnInfo actual)
    {
        if (!column.IsPrimarykey && column.IsNullable != actual.IsNullable) return true;
        if (column.Length > 0 && actual.Length > 0 && column.Length > actual.Length
            && column.PropertyInfo.PropertyType == typeof(string) && actual.DataType.Contains("char", StringComparison.OrdinalIgnoreCase)) return true;
        if (db.CurrentConnectionConfig.DbType == DbType.Sqlite)
            return new AuditSqliteCodeFirst { Context = db.CodeFirst.Context }.DifferentType(model, column, actual);
        if (db.CurrentConnectionConfig.DbType == DbType.MySql)
            return new SafeMySqlCodeFirst { Context = db.CodeFirst.Context }.DifferentType(column, actual);
        return new ProviderTypes { Context = db.CodeFirst.Context }.DifferentType(column, actual);
    }

    // SQL Server、PostgreSQL 和 Oracle 共用 SqlSugar 的类型映射，包含未指定 ColumnDataType 的字段。
    private sealed class ProviderTypes : CodeFirstProvider
    {
        internal bool DifferentType(EntityColumnInfo column, DbColumnInfo actual) => IsNoSamgeType(column, actual);
    }
}

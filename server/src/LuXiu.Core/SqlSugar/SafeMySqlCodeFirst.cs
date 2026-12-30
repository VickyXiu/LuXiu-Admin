namespace LuXiu.Core;

/// <summary>只对确实变化的列执行 DDL，严格模式下先补齐历史行，再收紧非空约束。</summary>
internal sealed class SafeMySqlCodeFirst : MySqlCodeFirst
{
    internal bool DifferentType(EntityColumnInfo column, DbColumnInfo actual)
    {
        // SqlSugar 将长 varchar 映射成 longtext，information_schema 对此不返回声明的字符宽度。
        if (IsTextStorage(column, actual)) return false;
        return IsNoSamgeType(column, actual);
    }

    private static bool IsTextStorage(EntityColumnInfo column, DbColumnInfo actual) =>
        column.PropertyInfo.PropertyType == typeof(string) && string.IsNullOrWhiteSpace(column.DataType)
        && string.Equals(actual.DataType, "longtext", StringComparison.OrdinalIgnoreCase);

    public override void ExistLogic(EntityInfo entity)
    {
        var table = entity.DbTableName;
        var existing = Context.DbMaintenance.GetColumnInfosByTableName(table, false)
            .ToDictionary(c => c.DbColumnName, StringComparer.OrdinalIgnoreCase);
        foreach (var column in entity.Columns.Where(c => !c.IsIgnore))
        {
            var name = column.DbColumnName ?? column.PropertyName;
            existing.TryGetValue(name, out var actual);
            if (actual != null && !EntitySchemaSync.Changed(Context, entity, column, actual)) continue;
            var target = EntityColumnToDbColumn(entity, table, column);
            if (actual != null && IsTextStorage(column, actual))
            {
                target.DataType = actual.DataType;
                target.Length = 0;
            }
            else if (actual != null && string.Equals(target.DataType, actual.DataType, StringComparison.OrdinalIgnoreCase)
                && column.PropertyInfo.PropertyType == typeof(string))
                target.Length = Math.Max(target.Length, actual.Length);
            var fill = !column.IsNullable && !column.IsPrimarykey && (actual == null || actual.IsNullable);
            if (fill) target.IsNullable = true;
            if (actual == null) Context.DbMaintenance.AddColumn(table, target);
            else if (!fill || DifferentType(column, actual)) Context.DbMaintenance.UpdateColumn(table, target);
            if (!fill) continue;

            Context.Ado.ExecuteCommand($"UPDATE `{table}` SET `{name}` = @value WHERE `{name}` IS NULL",
                new SugarParameter("@value", EntitySchemaSync.InitialValue(column)));
            target.IsNullable = false;
            Context.DbMaintenance.UpdateColumn(table, target);
        }
    }
}

namespace LuXiu.Core;

// SQLite CodeFirst omits column defaults on CREATE and adds nullable columns on ALTER.
// Keep the normal SqlSugar mapping for reads, writes, indexes and all other columns.
internal sealed class AuditSqliteCodeFirst : SqliteCodeFirst
{
    private const string Definition = "varchar(16) DEFAULT '" + ActorTypes.User + "'";
    private static bool IsActorColumn(string name) => name is "created_by_type" or "updated_by_type";

    /// <summary>使用数据库默认值创建两个主体类型列。</summary>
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
        base.ExistLogic(entity);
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

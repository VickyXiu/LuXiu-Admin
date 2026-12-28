using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace LuXiu.Core;

/// <summary>按物理库登记迁移，仅执行账本中尚未完成的步骤。</summary>
public sealed class SchemaMigrationRunner(IEnumerable<ISchemaMigration> migrations)
{
    /// <summary>按宿主注册的版本清单选择主库或独立库迁移。</summary>
    public static SchemaMigrationRunner For(Store store) =>
        (store.Plan ?? throw new InvalidOperationException("Missing schema plan.")).For(store);

    private static string Checksum(ISchemaMigration step) => Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes($"{step.Version}\n{step.Name}\n{step.Definition}")));

    /// <summary>在任何待执行步骤前校验完整历史，返回本次新登记的版本数。</summary>
    public int Run(Store store, bool apply = true, Action? checkpoint = null)
    {
        var steps = migrations.OrderBy(x => x.Version, StringComparer.Ordinal).ToArray();
        if (steps.Any(x => string.IsNullOrWhiteSpace(x.Version) || x.Version.Length > 64 ||
                string.IsNullOrWhiteSpace(x.Definition)) ||
            steps.DistinctBy(x => x.Version, StringComparer.OrdinalIgnoreCase).Count() != steps.Length)
            throw new Fault(ErrorCodes.MigrationConflict);
        var db = store.Db;
        var scope = store.TenantId == 0 ? "MAIN" : "TENANT";
        if (!db.DbMaintenance.IsAnyTable("sys_schema_migration", false))
        {
            if (!apply) throw new Fault(ErrorCodes.MigrationConflict);
            db.CodeFirst.InitTables<SchemaMigration>();
        }
        var history = db.Queryable<SchemaMigration>().ToList().OrderBy(x => x.Version, StringComparer.Ordinal).ToArray();
        if (history.Length > steps.Length || history.Where((row, i) => row.Scope != scope ||
                row.Version != steps[i].Version || row.Checksum != Checksum(steps[i])).Any())
            throw new Fault(ErrorCodes.MigrationConflict);
        if (!apply && history.Length != steps.Length) throw new Fault(ErrorCodes.MigrationConflict);
        foreach (var step in steps.Skip(history.Length))
        {
            checkpoint?.Invoke();
            var start = Stopwatch.GetTimestamp();
            step.Apply(store);
            db.Insertable(new SchemaMigration
            {
                Id = Yitter.IdGenerator.YitIdHelper.NextId(), Version = step.Version, Name = step.Name, Scope = scope,
                Checksum = Checksum(step), AppliedAt = DateTime.UtcNow,
                DurationMs = (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds
            }).ExecuteCommand();
        }
        return steps.Length - history.Length;
    }
}

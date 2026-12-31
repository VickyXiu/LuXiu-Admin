using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace LuXiu.Core;

/// <summary>由 HealthChecks 分别建立探测作用域并控制各自的超时时间。</summary>
public sealed class DatabaseHealthCheckService(Database database) : IHealthCheck
{
    /// <inheritdoc/>
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
    {
        var db = database.Main.Db;
        var connection = (System.Data.Common.DbConnection)db.Ado.Connection;
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = db.CurrentConnectionConfig.DbType == DbType.Oracle ? "SELECT 1 FROM dual" : "SELECT 1";
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) == 1
            ? HealthCheckResult.Healthy() : HealthCheckResult.Degraded();
    }
}

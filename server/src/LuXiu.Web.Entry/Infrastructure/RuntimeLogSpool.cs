using Microsoft.AspNetCore.DataProtection;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;

/// <summary>数据库短时不可写时加密暂存运行异常，按物理库标识和原日志 ID 幂等补写。</summary>
public sealed class RuntimeLogSpool
{
    private readonly string directory;
    private readonly string prefix;
    private readonly IDataProtector protector;
    private readonly IServiceScopeFactory factory;
    private readonly ILogger<RuntimeLogSpool> logger;
    private readonly int batch;

    /// <summary>仅识别本应用当前作用域产生的队列文件，忽略旧系统数据。</summary>
    public RuntimeLogSpool(IConfiguration cfg, IDataProtectionProvider provider, IServiceScopeFactory factory,
        ILogger<RuntimeLogSpool> logger)
    {
        var scope = cfg["RuntimeLog:Scope"];
        if (string.IsNullOrWhiteSpace(scope)) throw new InvalidOperationException("RuntimeLog__Scope is required.");
        prefix = "lx-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(scope))) + "-";
        var path = cfg["RuntimeLog:SpoolDirectory"];
        directory = string.IsNullOrWhiteSpace(path) ? Path.Combine(StoragePaths.Root(cfg), "runtime-logs")
            : Path.GetFullPath(path, AppContext.BaseDirectory);
        protector = provider.CreateProtector("LuXiu.RuntimeLog.v1", scope);
        this.factory = factory;
        this.logger = logger;
        batch = cfg.Number("RuntimeLog:ReplayBatchSize");
        cfg.Number("RuntimeLog:RetryMs");
    }

    /// <summary>单条日志先写临时文件，写完后原子发布。</summary>
    public void Enqueue(AuditLog entry)
    {
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, $"{prefix}{entry.Id}.pending");
        var temp = file + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllBytes(temp, protector.Protect(JsonSerializer.SerializeToUtf8Bytes(entry)));
            File.Move(temp, file);
        }
        finally { File.Delete(temp); }
    }

    /// <summary>每轮有界补写。失败保留原文件，遇到已入库的主键只确认完成。</summary>
    public void Replay(CancellationToken token, bool strict = false)
    {
        if (!Directory.Exists(directory)) return;
        using var scope = factory.CreateScope();
        foreach (var path in Directory.EnumerateFiles(directory, prefix + "*.pending").Take(batch))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var entry = JsonSerializer.Deserialize<AuditLog>(protector.Unprotect(File.ReadAllBytes(path)))!;
                var database = scope.ServiceProvider.GetRequiredService<Database>();
                if (entry.TenantId == 0) entry.TenantId = Store.Platform;
                var db = database.For(database.Main.Get<Tenant>(entry.TenantId)).Db;
                if (!db.Queryable<AuditLog>().Any(x => x.Id == entry.Id)) db.Insertable(entry).ExecuteCommand();
                File.Delete(path);
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                logger.LogWarning("Runtime log replay failed ({Type}).", ex.GetType().Name);
                if (strict) throw;
            }
        }
    }
}

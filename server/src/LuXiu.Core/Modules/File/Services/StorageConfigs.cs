using System.Net.Sockets;

namespace LuXiu.Core;

/// <summary>存储配置管理。</summary>
public sealed class StorageConfigs(Database db, SecretValues secrets, LocalFiles files, IErrorMessageLocalizer errors, RuntimeSettings settings)
{
    private Store Main => db.Context;
    private ISugarQueryable<StorageConfig> Rows() => Main.Rows<StorageConfig>();
    private static bool KnownProvider(string provider) => Dictionaries.StorageProviders.Any(p => p.Value == provider);

    /// <summary>按存储配置所属范围读取。</summary>
    public StorageConfig Detail(long id) => Rows().First(s => s.Id == id) ?? throw Fault.Missing();

    /// <summary>分页查询脱敏配置。</summary>
    public Page<StorageConfig> List(Query query, string? provider)
    {
        if (!string.IsNullOrEmpty(provider) && !KnownProvider(provider)) throw new Fault(ErrorCodes.StorageProviderInvalid);
        var key = query.Text;
        return query.Read(Rows().WhereIF(query.Status.HasValue, s => s.Status == query.Status)
            .WhereIF(!string.IsNullOrEmpty(provider), s => s.Provider == provider)
            .WhereIF(key != "", s => s.Code.Contains(key) || s.Name.Contains(key)));
    }

    private void LockDefault()
    {
        var id = Main.Owner;
        Main.Db.Updateable<StorageConfig>().SetColumns(s => s.Version == s.Version).Where(s => s.TenantId == id).ExecuteCommand();
    }

    /// <summary>只切换同一作用域内的默认配置。</summary>
    public StorageConfig Select(long id) => Main.Atomic(() =>
    {
        LockDefault();
        var row = Detail(id);
        if (row.Status != 1) throw new Fault(ErrorCodes.StorageDefaultProtected);
        if (row.IsDefault) return row;
        Reset(id);
        row.IsDefault = true;
        return Main.Save(row, row.Version);
    });

    private void Reset(long id)
    {
        foreach (var old in Rows().Where(s => s.IsDefault && s.Id != id).ToList())
        {
            old.IsDefault = false;
            Main.Save(old, old.Version);
        }
    }

    /// <summary>保存配置并处理默认项。</summary>
    public StorageConfig Save(long? id, StorageInput input) => Main.Atomic(() =>
    {
        LockDefault();
        var row = id.HasValue ? Detail(id.Value) : new StorageConfig();
        if (!KnownProvider(input.Provider) || id.HasValue && row.Code != input.Code)
            throw new Fault(ErrorCodes.StorageProviderInvalid);
        if ((row.IsDefault && !Present(input.IsDefault)) || (input.Status != 1 && Present(input.IsDefault)))
            throw new Fault(ErrorCodes.StorageDefaultProtected);
        row.Code = Key(input.Code);
        row.Name = Required(input.Name, 100);
        row.Provider = input.Provider;
        row.PathStyle = Present(input.PathStyle);
        row.Endpoint = Optional(input.Endpoint, 255);
        row.Region = Optional(input.Region, 64);
        row.Bucket = Optional(input.Bucket, 128);
        row.BasePath = LocalFiles.Validate(Optional(input.BasePath, 255));
        row.Status = Status(input.Status);
        row.Remark = Optional(input.Remark, 500);
        if (row.Provider != "LOCAL")
        {
            StorageRules.Endpoint(row.Endpoint);
            if (row.Bucket == "" || row.Bucket.Contains("..") || row.Bucket.Contains('/') || row.Bucket.Contains('\\')) throw new Fault(ErrorCodes.StorageProviderInvalid);
        }
        else
        {
            row.Endpoint = "";
            LocalFiles.Validate(row.Bucket);
        }
        var purpose = $"{Main.Owner}:{row.Code}";
        row.AccessKey = secrets.Protect("storage:access:" + purpose, Optional(input.AccessKey, 1024), row.AccessKey);
        row.SecretKey = secrets.Protect("storage:secret:" + purpose, Optional(input.SecretKey, 1024), row.SecretKey);
        if (Present(input.IsDefault)) Reset(row.Id);
        row.IsDefault = Present(input.IsDefault);
        return id.HasValue ? Main.Save(row, input.Version) : Main.Add(row);
    });

    /// <summary>删除未被引用的配置。</summary>
    public void Delete(long id) => Main.Atomic(() =>
    {
        LockDefault();
        var row = Detail(id);
        if (row.IsDefault) throw new Fault(ErrorCodes.StorageDefaultProtected);
        row.Code = "#deleted-" + id;
        row.SecretKey = row.AccessKey = "";
        Main.Remove(row);
        return true;
    });

    /// <summary>检查配置可用性。</summary>
    public async Task<StorageProbe> Test(long id, string language, CancellationToken cancellation)
    {
        var row = Detail(id);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        bool ok;
        try
        {
            if (row.Provider == "LOCAL") files.Probe(row.RelativeRoot);
            else
            {
                var uri = StorageRules.Endpoint(row.Endpoint);
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                limit.CancelAfter(settings.Number("file.probe_timeout_ms"));
                using var client = new TcpClient();
                await client.ConnectAsync(uri.Host, uri.Port, limit.Token);
            }
            ok = true;
        }
        catch (Exception ex) when (!cancellation.IsCancellationRequested &&
            ex is IOException or UnauthorizedAccessException or SocketException or OperationCanceledException)
        {
            ok = false;
        }
        string detail = ok ? (RequestLanguage.IsEnglish(language) ? "Reachable" : "连接正常")
            : errors.Localize(ErrorCodes.StorageUnavailable, language, new Dictionary<string, object>());
        return new(ok, row.Provider, detail, DateTime.UtcNow) { LatencyMs = timer.ElapsedMilliseconds,
            PathStyle = row.PathStyle, BasePath = row.BasePath, Endpoint = row.Endpoint, Bucket = row.Bucket, Region = row.Region };
    }

    internal Page<StorageConfig> List(Query query, string? provider, bool english)
    {
        var page = List(query, provider);
        if (english)
            foreach (var row in page.Items)
                if (row is { Code: "local-default", Name: "本地存储", CreatedByType: ActorTypes.System })
                    row.Name = "Local storage";
        return page;
    }
}

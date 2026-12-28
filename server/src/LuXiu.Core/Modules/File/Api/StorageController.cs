/// <summary>对象存储配置接口。</summary>
[Route("api/v1/storage-configs")]
public sealed class StorageController(StorageConfigs service) : Api
{
    /// <summary>分页查询存储配置，隐藏密钥。</summary>
    [HttpGet, RequirePermission("settings.view", "settings.manage")]
    public Result<Page<StorageConfig>> List([FromQuery] Query query, string? provider)
    {
        var page = service.List(query, provider);
        if (English)
            foreach (var row in page.Items)
                if (row is { Code: "local-default", Name: "本地存储", CreatedByType: ActorTypes.System })
                    row.Name = "Local storage";
        return Send(page);
    }
    /// <summary>查看脱敏后的存储配置。</summary>
    [HttpGet("{id:long}"), RequirePermission("settings.view", "settings.manage")]
    public Result<StorageConfig> Detail(long id) => Send(service.Detail(id));
    /// <summary>新增存储配置。</summary>
    [RequirePermission("settings.manage")]
    [HttpPost]
    public Result<StorageConfig> Create(StorageInput input) => Send(service.Save(null, input));
    /// <summary>更新存储配置，密钥留空时保留原值。</summary>
    [RequirePermission("settings.manage")]
    [HttpPut("{id:long}")]
    public Result<StorageConfig> Update(long id, StorageInput input) => Send(service.Save(id, input));
    /// <summary>删除未被引用的存储配置。</summary>
    [RequirePermission("settings.manage")]
    [HttpDelete("{id:long}")]
    public Result<bool> Delete(long id)
    {
        service.Delete(id);
        return Done();
    }
    /// <summary>切换当前租户默认存储。</summary>
    [HttpPut("{id:long}/default"), RequirePermission("settings.manage")]
    public Result<StorageConfig> Select(long id) => Send(service.Select(id));

    /// <summary>检查存储配置的可用性。</summary>
    [RequirePermission("settings.manage")]
    [HttpPost("{id:long}/test")]
    public async Task<Result<StorageProbe>> Test(long id, CancellationToken cancellation)
        => Send(await service.Test(id, RequestLanguage.Resolve(Request), cancellation));
}

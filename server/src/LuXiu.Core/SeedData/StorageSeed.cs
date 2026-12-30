namespace LuXiu.Core;

/// <summary>内置存储配置种子。</summary>
[SeedOrder(40)]
public sealed class StorageSeed : IModuleSeed
{
    void IModuleSeed.Apply(Store main) => Apply(main);

    internal static StorageConfig Local(bool isDefault) =>
        new() { Code = "local-default", Name = "本地存储", Provider = "LOCAL", Status = (int)CommonStatusEnum.Enabled, PathStyle = true, IsDefault = isDefault };

    /// <summary>补齐缺失的内置存储配置。</summary>
    public static void Apply(Store db)
    {
        if (db.Rows<StorageConfig>().Any(s => s.Code == "local-default")) return;
        var local = Local(!db.Rows<StorageConfig>().Any(s => s.IsDefault));
        local.Id = SeedId.For<StorageConfig>(local.Code);
        db.Add(local);
    }
}

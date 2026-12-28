namespace LuXiu.Core;

/// <summary>内置存储配置种子。</summary>
public static class StorageSeed
{
    internal static StorageConfig Local(bool isDefault) =>
        new() { Code = "local-default", Name = "本地存储", Provider = "LOCAL", Status = (int)CommonStatusEnum.Enabled, PathStyle = true, IsDefault = isDefault };

    /// <summary>补齐缺失的内置存储配置。</summary>
    public static void Apply(Store db)
    {
        if (!db.Rows<StorageConfig>().Any(s => s.Code == "local-default"))
            db.Add(Local(!db.Rows<StorageConfig>().Any(s => s.IsDefault)));
    }
}

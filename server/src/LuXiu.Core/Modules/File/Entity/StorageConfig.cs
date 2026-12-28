using System.Text.Json.Serialization;

namespace LuXiu.Core;

/// <summary>文件存储配置与受保护的连接信息。</summary>
[SugarTable("sys_storage_config")]
[SugarIndex("ux_storage_per_tenant", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class StorageConfig : EntityBaseTenant
{
    /// <summary>业务编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 64)]
    public string Code { get; set; } = "";
    /// <summary>名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>存储服务类型。</summary>
    [SugarColumn(ColumnName = "provider", Length = 16)]
    public string Provider { get; set; } = "";
    /// <summary>服务端点。</summary>
    [SugarColumn(ColumnName = "endpoint", Length = 255)]
    public string Endpoint { get; set; } = "";
    /// <summary>存储桶名称。</summary>
    [SugarColumn(ColumnName = "bucket", Length = 128)]
    public string Bucket { get; set; } = "";
    /// <summary>存储区域。</summary>
    [SugarColumn(ColumnName = "region", Length = 64)]
    public string Region { get; set; } = "";
    /// <summary>存储基础路径。</summary>
    [SugarColumn(ColumnName = "base_path", Length = 255)]
    public string BasePath { get; set; } = "";
    /// <summary>存储访问标识。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "access_key", ColumnDataType = "text")]
    public string AccessKey { get; set; } = "";
    /// <summary>存储访问密钥。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "secret_key", ColumnDataType = "text")]
    public string SecretKey { get; set; } = "";
    /// <summary>是否为默认项。</summary>
    [SugarColumn(ColumnName = "is_default")]
    public bool IsDefault { get; set; }
    /// <summary>状态。</summary>
    [SugarColumn(ColumnName = "status")]
    public int Status { get; set; }
    /// <summary>备注。</summary>
    [SugarColumn(ColumnName = "remark", Length = 500)]
    public string Remark { get; set; } = "";
    /// <summary>脱敏访问标识。</summary>
    [SugarColumn(IsIgnore = true), JsonPropertyName("accessKey")]
    public string MaskedAccessKey => Parameter.Mask(AccessKey);
    /// <summary>脱敏密钥。</summary>
    [SugarColumn(IsIgnore = true), JsonPropertyName("secretKey")]
    public string MaskedSecretKey => Parameter.Mask(SecretKey);
    /// <summary>是否已配置存储访问密钥。</summary>
    [SugarColumn(IsIgnore = true)] public bool HasCredentials => AccessKey.Length > 0 && SecretKey.Length > 0;
    /// <summary>按路径访问存储桶。</summary>
    [SugarColumn(ColumnName = "path_style", DefaultValue = "1")]
    public bool PathStyle { get; set; }
    internal string RelativeRoot => Provider == "LOCAL" && Bucket.Length > 0
        ? string.Join('/', new[] { Bucket, BasePath }.Where(x => x.Length > 0)) : BasePath;
}

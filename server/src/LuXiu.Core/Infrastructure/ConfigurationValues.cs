using System.Globalization;

namespace LuXiu.Core;

/// <summary>校验已合并的配置，异常仅标识配置路径，不包含输入值。</summary>
public static class ConfigurationValues
{
    private static InvalidOperationException Invalid(IConfiguration cfg, string key) =>
        new($"Missing or invalid configuration: {(cfg is IConfigurationSection section ? section.Path + ":" : "")}{key}.");

    /// <summary>要求配置项存在且不为空白。</summary>
    public static string RequiredText(this IConfiguration cfg, string key) =>
        cfg[key]?.Trim() is { Length: > 0 } text ? text : throw Invalid(cfg, key);

    /// <summary>读取必须显式配置的开关。</summary>
    public static bool Switch(this IConfiguration cfg, string key) =>
        bool.TryParse(cfg[key], out var value) ? value : throw Invalid(cfg, key);

    /// <summary>读取正整数，可根据字段约束指定允许范围。</summary>
    public static int Number(this IConfiguration cfg, string key, int min = 1, int max = int.MaxValue) =>
        int.TryParse(cfg[key], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) &&
        value >= min && value <= max ? value : throw Invalid(cfg, key);

    /// <summary>种子未指定覆盖值时使用内置整数，显式提供时沿用原范围校验。</summary>
    public static int SeedNumber(this IConfiguration cfg, string key, int initial, int min = 1, int max = int.MaxValue) =>
        cfg[key] == null ? initial : cfg.Number(key, min, max);

    /// <summary>仅在没有显式配置时采用种子开关。</summary>
    public static bool SeedSwitch(this IConfiguration cfg, string key, bool initial) =>
        cfg[key] == null ? initial : cfg.Switch(key);

    /// <summary>校验操作系统可解析的时区。</summary>
    public static TimeZoneInfo Zone(this IConfiguration cfg, string key) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(cfg.RequiredText(key), out var zone) ? zone : throw Invalid(cfg, key);
}

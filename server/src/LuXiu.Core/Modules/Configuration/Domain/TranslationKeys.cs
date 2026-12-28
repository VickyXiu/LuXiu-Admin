using System.Text.RegularExpressions;

namespace LuXiu.Core;

/// <summary>按实体类型校验译文键和字段名。</summary>
public static class TranslationKeys
{
    internal static bool IsContentField(string entity, long id, string field) =>
        id > 0 && (entity, field) is ("SysMenu", "title") or ("SysDictType", "name") or ("SysDictData", "label");

    /// <summary>区分全局错误码与实体字段，保留键名大小写。</summary>
    public static void Check(string entity, long id, string field, string lang)
    {
        if (string.IsNullOrWhiteSpace(entity) || string.IsNullOrWhiteSpace(field) || string.IsNullOrWhiteSpace(lang))
            throw new Fault(ErrorCodes.TranslationInvalid);
        var valid = entity switch
        {
            "SysErrorCode" => id == 0 && ErrorCatalog.All.ContainsKey(field),
            // 系统实体只允许现行内容字段，其他业务实体仍可使用自定义译文键。
            _ when entity.StartsWith("Sys", StringComparison.OrdinalIgnoreCase) => IsContentField(entity, id, field),
            _ => id > 0 && Regex.IsMatch(entity, @"^[A-Z][a-zA-Z0-9_]{0,95}\z") &&
                Regex.IsMatch(field, @"^[a-z][a-zA-Z0-9_]{0,127}\z")
        };
        if (!valid) throw new Fault(ErrorCodes.TranslationInvalid);
    }
}

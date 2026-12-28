namespace LuXiu.Core;

/// <summary>结构化文档校验。</summary>
public static class Documents
{
    /// <summary>校验输入文档格式及限制。</summary>
    public static string Validate(string json, string field, Func<JsonElement, bool>? validate = null)
    {
        try
        {
            using var doc = JsonDocument.Parse(Required(json, 1_000_000, field));
            var root = doc.RootElement;
            if (root.ValueKind is (JsonValueKind.Object or JsonValueKind.Array) && (validate == null || validate(root)))
                return json;
        }
        catch (JsonException) { }
        throw new Fault(ErrorCodes.DocumentInvalid, ("field", field));
    }
}

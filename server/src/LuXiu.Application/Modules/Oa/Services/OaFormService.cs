using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace LuXiu.Application;

/// <summary>冻结表单构建器的静态字段，读、写和打印共用同一份权限投影。</summary>
internal sealed class OaFormService
{
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed record Option(string Label, JsonElement Value, bool? Disabled);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed record Field(string Key, string Label, string Kind, bool? Required, bool? Disabled,
        string? Placeholder, string? Help, decimal? Min, decimal? Max, int? Precision, bool? Multiple, bool? Clearable, Option[]? Options,
        [property: JsonNumberHandling(JsonNumberHandling.Strict)] int? Span = null);

    private readonly Dictionary<string, JsonElement> schema = [];
    internal Dictionary<string, Field> Fields { get; } = [];
    private static Fault Invalid() => new(ErrorCodes.OaFormInvalid);

    private OaFormService() { }
    internal static OaFormService Custom() => new();
    internal static OaFormService Frozen(OaVersion version) => version.BindingMode == "CUSTOM_ROUTE"
        ? Custom() : new OaFormService(version.FormJson);

    internal OaFormService(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) throw Invalid();
        try
        {
            var items = JsonSerializer.Deserialize<JsonElement[]>(json);
            if (items is not { Length: > 0 and <= 200 }) throw Invalid();
            foreach (var item in items)
            {
                var field = item.Deserialize<Field>(JsonSerializerOptions.Web) ?? throw Invalid();
                if (!ValidKey(field.Key) || !Fields.TryAdd(field.Key, field) || string.IsNullOrWhiteSpace(field.Label) ||
                    field.Kind is not ("text" or "textarea" or "integer" or "date" or "select" or "switch" or "user") ||
                    field.Span is < 1 or > 24 || field.Min > field.Max || field.Precision is not (null or 0) ||
                    (field.Kind != "integer" && (field.Min != null || field.Precision != null || field.Max < 0)) ||
                    (field.Kind != "select" && field.Options != null) ||
                    (field.Kind is not ("select" or "user") && (field.Multiple != null || field.Clearable != null)))
                    throw Invalid();
                if (field.Kind == "select")
                {
                    HashSet<string> values = [];
                    if (field.Options is not { Length: > 0 } || field.Options.Any(o => o == null ||
                        string.IsNullOrWhiteSpace(o.Label) || !Scalar(o.Value) ||
                        string.IsNullOrWhiteSpace(Text(o.Value)) || !values.Add(Text(o.Value)))) throw Invalid();
                }
                schema.Add(field.Key, item);
            }
        }
        catch (JsonException) { throw Invalid(); }
    }

    private static bool ValidKey(string key) => key is { Length: > 0 and <= 64 } &&
        Regex.IsMatch(key, @"\A[a-zA-Z_][a-zA-Z0-9_]*\z") && !key.StartsWith("__v_", StringComparison.Ordinal) &&
        key is not ("__proto__" or "prototype" or "constructor" or "toString" or "valueOf" or "hasOwnProperty" or
            "toLocaleString" or "isPrototypeOf" or "propertyIsEnumerable" or "__defineGetter__" or "__defineSetter__" or
            "__lookupGetter__" or "__lookupSetter__");

    internal static string Text(JsonElement value) => value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText();
    private static bool Scalar(JsonElement value) => value.ValueKind is JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False;

    internal void ValidateAccess(OaNodeInput node)
    {
        if (Fields.Count == 0 && node.FieldPermissions == null) return;
        if (node.FieldPermissions is not { } map || map.Count != Fields.Count ||
            Fields.Values.Any(f => !map.TryGetValue(f.Key, out var level) ||
                level is not ("EDIT" or "READONLY" or "HIDDEN") || level == "EDIT" && (node.Type == "CC" || f.Disabled == true)))
            throw new Fault(ErrorCodes.OaFieldInvalid);
    }

    internal JsonElement[] Visible(Dictionary<string, string> permissions) =>
        schema.Where(p => permissions.TryGetValue(p.Key, out var level) && level != "HIDDEN").Select(p => p.Value).ToArray();

    internal static Dictionary<string, string> Permissions(OaNodeInput node, bool editable) =>
        (node.FieldPermissions ?? []).Where(p => p.Value != "HIDDEN").ToDictionary(p => p.Key, p => editable ? p.Value : "READONLY");

    // 监控人不占用任何办理节点。任一节点明确隐藏的字段都不通过监控详情披露。
    internal static Dictionary<string, string> MonitorPermissions(OaNodeInput[] tree)
    {
        var permissions = Permissions(tree[0], false);
        foreach (var node in OaFlowService.Flatten(tree).Where(n => n.Type is "APPROVAL" or "CC"))
            foreach (var (key, mode) in node.FieldPermissions ?? [])
                if (mode == "HIDDEN") permissions.Remove(key);
        return permissions;
    }

    internal void Apply(OaNodeInput node, Dictionary<string, JsonElement> data, Dictionary<string, JsonElement>? changes)
    {
        foreach (var (key, value) in changes ?? [])
        {
            if (node.FieldPermissions == null || !node.FieldPermissions.TryGetValue(key, out var level) || level != "EDIT" ||
                !Fields.TryGetValue(key, out var field) || !Accepts(field, value))
                throw new Fault(ErrorCodes.OaFieldInvalid);
            data[key] = value;
        }
        foreach (var field in Fields.Values.Where(f => f.Required == true && node.FieldPermissions![f.Key] == "EDIT"))
            if (!data.TryGetValue(field.Key, out var value) || Empty(value)) throw new Fault(ErrorCodes.OaFieldInvalid);
        if (JsonSerializer.SerializeToUtf8Bytes(data).Length > 512_000) throw new Fault(ErrorCodes.OaFieldInvalid);
    }

    private static bool Empty(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => true,
        JsonValueKind.String => string.IsNullOrWhiteSpace(value.GetString()),
        JsonValueKind.Array => value.GetArrayLength() == 0,
        _ => false
    };

    private static bool Accepts(Field field, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Null) return true;
        bool Choice(JsonElement item) => Scalar(item) && field.Options!.Any(o =>
            o.Disabled != true && JsonElement.DeepEquals(o.Value, item));
        return field.Kind switch
        {
            "text" or "textarea" => value.ValueKind == JsonValueKind.String &&
                value.GetString()!.Length <= Math.Min(32_768m, field.Max ?? 32_768m),
            "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) &&
                !(number < field.Min || number > field.Max),
            "date" => value.ValueKind == JsonValueKind.String && DateOnly.TryParseExact(value.GetString(),
                "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
            "switch" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            "select" when field.Multiple == true => value.ValueKind == JsonValueKind.Array &&
                value.GetArrayLength() <= field.Options!.Length && value.EnumerateArray().All(Choice) &&
                value.EnumerateArray().Select(Text).Distinct().Count() == value.GetArrayLength(),
            "select" => Choice(value),
            "user" => (value.ValueKind == JsonValueKind.Array) == (field.Multiple == true) &&
                UserIds(value) is { Length: <= 100 },
            _ => false
        };
    }

    internal static long[] UserIds(JsonElement value)
    {
        if (Empty(value)) return [];
        var values = value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().ToArray() : [value];
        if (values.Length > 100) throw OaFlowService.AssigneeError();
        var ids = values.Select(v => v.ValueKind is JsonValueKind.Number or JsonValueKind.String &&
            long.TryParse(Text(v), NumberStyles.None, CultureInfo.InvariantCulture, out long id) && id > 0
                ? id : throw OaFlowService.AssigneeError()).ToArray();
        return ids.Distinct().Count() == ids.Length ? ids : throw OaFlowService.AssigneeError();
    }

    internal void ValidatePeople(Store db, Dictionary<string, JsonElement> data)
    {
        var ids = Fields.Values.Where(f => f.Kind == "user" && data.ContainsKey(f.Key))
            .SelectMany(f => UserIds(data[f.Key])).Distinct().ToArray();
        if (ids.Length > 0 && db.Rows<User>().Count(u => u.Status == 1 && ids.Contains(u.Id)) != ids.Length)
            throw OaFlowService.AssigneeError();
    }

    internal bool MissingRequired(OaNodeInput node, Dictionary<string, JsonElement> data) => Fields.Values
        .Any(f => f.Required == true && node.FieldPermissions![f.Key] == "EDIT" &&
            (!data.TryGetValue(f.Key, out var value) || Empty(value)));
}

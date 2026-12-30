namespace LuXiu.Core;

// 删除以键记录，不把缺失等同于删除。新发布的全局键因而可直接被企业继承。
internal sealed record InterfaceDelta(Dictionary<string, string> Changed, HashSet<string> Removed)
{
    internal static Dictionary<string, string> Texts(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(json)!;

    internal static InterfaceDelta Parse(string? json) => string.IsNullOrWhiteSpace(json) || json == "{}"
        ? new([], []) : JsonSerializer.Deserialize<InterfaceDelta>(json, JsonSerializerOptions.Web)!;

    internal string Encode() => JsonSerializer.Serialize(this, JsonSerializerOptions.Web);
    internal bool Empty => Changed.Count == 0 && Removed.Count == 0;
    internal IEnumerable<string> Keys => Changed.Keys.Concat(Removed);

    internal static string Merge(string source, string? edits)
    {
        var delta = Parse(edits);
        return delta.Empty ? source : JsonSerializer.Serialize(delta.Apply(source));
    }

    internal Dictionary<string, string> Apply(string source)
    {
        var result = Texts(source);
        foreach (var key in Removed) result.Remove(key);
        foreach (var (key, value) in Changed) result[key] = value;
        return result;
    }

    internal static InterfaceDelta Between(string source, Dictionary<string, string> target)
    {
        var baseline = Texts(source);
        return new(target.Where(p => baseline.GetValueOrDefault(p.Key) != p.Value).ToDictionary(),
            baseline.Keys.Except(target.Keys).ToHashSet());
    }

    internal bool Restore(string key) => Changed.Remove(key) | Removed.Remove(key);
}

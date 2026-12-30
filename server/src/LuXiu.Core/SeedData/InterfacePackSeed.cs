namespace LuXiu.Core;

/// <summary>按上次内置基准独立合并发布包与草稿，避免把未发布的修改带到线上。</summary>
internal static class InterfacePackSeed
{
    private sealed record Seed(string Json, Dictionary<string, string> Texts);
    private sealed record Baseline(HashSet<string> Keys, Dictionary<string, string> Originals);
    private sealed record Upgrade(HashSet<string> Keys, Dictionary<string, Dictionary<string, string>> PreviousValues);
    private static readonly Lazy<Dictionary<string, Seed>> Current = new(() =>
    {
        using var stream = typeof(LanguageSeed).Assembly.GetManifestResourceStream("InterfaceTexts.json")!;
        using var data = JsonDocument.Parse(stream);
        return data.RootElement.EnumerateObject().ToDictionary(p => p.Name,
            p => new Seed(p.Value.GetRawText(), p.Value.Deserialize<Dictionary<string, string>>()!));
    });
    // 首次接管已手动发布的旧包才读取。仅记录旧版键名及变更、退役前的原文，绝不作为展示来源。
    private static readonly Lazy<Upgrade> Previous = new(() =>
    {
        using var stream = typeof(LanguageSeed).Assembly.GetManifestResourceStream("InterfacePackUpgrade20261229.json")!;
        return JsonSerializer.Deserialize<Upgrade>(stream)!;
    });

    private static Baseline ReadBaseline(InterfacePack pack, Language language)
    {
        var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(pack.SeedSnapshot ?? pack.Published)!;
        var keys = texts.Keys.ToHashSet();
        // 首版发布内容就是内置种子，即使管理员已单独编辑了草稿。
        if (pack.SeedSnapshot != null || language.PublishedVersion <= 1) return new(keys, texts);
        // 保留已发布的删除操作，只更新能证实仍为旧版原文的项。
        keys.UnionWith(Previous.Value.Keys);
        var known = Previous.Value.PreviousValues.GetValueOrDefault(language.Code) ?? [];
        return new(keys, known.Where(p => texts.GetValueOrDefault(p.Key) == p.Value).ToDictionary());
    }

    internal static bool Apply(Store db, Language language)
    {
        if (!Current.Value.TryGetValue(language.Code, out var seed)) return false;
        var saved = db.Rows<InterfacePack>().Where(p => p.LanguageId == language.Id)
            .Select(p => new { p.Id, p.SeedSnapshot }).First();
        if (saved?.SeedSnapshot == seed.Json) return false;
        if (saved == null)
        {
            db.Add(new InterfacePack { LanguageId = language.Id, Draft = seed.Json, Published = seed.Json, SeedSnapshot = seed.Json });
        }
        else
        {
            var pack = db.Get<InterfacePack>(saved.Id);
            var baseline = ReadBaseline(pack, language);
            var published = Merge(pack.Published, seed, baseline);
            var draft = pack.Draft == pack.Published ? published : Merge(pack.Draft, seed, baseline);
            var publishing = published != pack.Published;
            if (!publishing && draft == pack.Draft)
            {
                // 只补基准时不改变草稿乐观锁、发布时间或缓存版本。
                var tenant = db.Owner;
                var count = db.Db.Updateable<InterfacePack>().SetColumns(p => p.SeedSnapshot == seed.Json)
                    .Where(p => p.TenantId == tenant && p.Id == pack.Id && !p.IsDeleted && p.Version == pack.Version)
                    .ExecuteCommand();
                if (count != 1) throw Fault.Conflict();
                return false;
            }
            pack.Published = published;
            pack.Draft = draft;
            pack.SeedSnapshot = seed.Json;
            db.Save(pack, pack.Version);
            if (!publishing) return true;
        }
        language.PublishedVersion++;
        db.Save(language, language.Version);
        return true;
    }

    private static string Merge(string json, Seed seed, Baseline baseline)
    {
        var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(json)!;
        var changed = false;
        foreach (var (key, old) in baseline.Originals)
        {
            if (!texts.TryGetValue(key, out var value) || value != old) continue;
            if (!seed.Texts.TryGetValue(key, out var next)) texts.Remove(key);
            else if (next != old) texts[key] = next;
            else continue;
            changed = true;
        }
        // 旧基准中存在而当前副本中缺失的是主动删除，新增键也不能覆盖同名自定义词条。
        foreach (var (key, value) in seed.Texts)
            if (!baseline.Keys.Contains(key)) changed |= texts.TryAdd(key, value);
        if (!changed) return json;
        return texts.Count == seed.Texts.Count && texts.All(p => seed.Texts.GetValueOrDefault(p.Key) == p.Value)
            ? seed.Json : JsonSerializer.Serialize(texts);
    }
}

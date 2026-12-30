namespace LuXiu.Core;

/// <summary>内置语言的唯一原文来源。企业仅存相对于全局发布包的增量。</summary>
internal static class InterfacePackSeed
{
    private static readonly Lazy<Dictionary<string, string>> Current = new(() =>
    {
        using var stream = typeof(LanguageSeed).Assembly.GetManifestResourceStream("InterfaceTexts.json")!;
        using var data = JsonDocument.Parse(stream);
        return data.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetRawText());
    });

    internal static string? Source(string code) => Current.Value.GetValueOrDefault(code);

    internal static bool Apply(Store db, Language language)
    {
        if (!Current.Value.TryGetValue(language.Code, out var seed)) return false;
        var pack = db.Rows<InterfacePack>().First(p => p.LanguageId == language.Id);
        if (pack == null)
        {
            db.Add(new InterfacePack { Id = SeedId.For<InterfacePack>(language.Code), LanguageId = language.Id,
                Draft = seed, Published = seed });
        }
        else
        {
            var published = InterfaceDelta.Merge(seed, pack.PublishedEdits);
            var draft = InterfaceDelta.Merge(seed, pack.DraftEdits);
            if (published == pack.Published && draft == pack.Draft) return false;
            var publishing = published != pack.Published;
            pack.Published = published;
            pack.Draft = draft;
            db.Save(pack, pack.Version);
            if (!publishing) return true;
        }
        language.PublishedVersion++;
        db.Save(language, language.Version);
        return true;
    }
}

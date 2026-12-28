namespace LuXiu.Core;

/// <summary>内置语种种子。</summary>
public static class LanguageSeed
{
    private const string Chinese = "zh-CN";
    private const string ChineseName = "简体中文";
    private const string LeftToRight = "LTR";

    internal static string DefaultCode(IConfiguration? cfg) =>
        cfg?["Localization:DefaultLanguageCode"]?.Trim() ?? Chinese;

    /// <summary>补齐缺失的内置语种。</summary>
    public static void Apply(Store db, IConfiguration cfg)
    {
        var language = DefaultCode(cfg);
        var direction = cfg["Localization:DefaultLanguageDirection"]?.Trim() ?? LeftToRight;
        var defaultName = cfg["Localization:DefaultLanguageName"] == null ? ChineseName : cfg.RequiredText("Localization:DefaultLanguageName");
        if (language.Length < 2) throw new InvalidOperationException("Invalid Localization:DefaultLanguageCode.");
        if (direction is not ("LTR" or "RTL")) throw new InvalidOperationException("Invalid Localization:DefaultLanguageDirection.");
        var hasDefault = db.Rows<Language>().Any(l => l.IsDefault);
        foreach (var (code, name, format) in new[] {
            (language, defaultName, "yyyy-MM-dd"),
            (Chinese, ChineseName, "yyyy-MM-dd"), ("en-US", "English", "MM/dd/yyyy") })
        {
            var row = db.Rows<Language>().First(l => l.Code == code);
            if (row == null)
                row = db.Add(new Language { Code = code, Name = name, IsoCode = code[..2], UrlCode = code,
                    Direction = code == language ? direction : LeftToRight, DateFormat = format, TimeFormat = "HH:mm:ss", WeekStart = 1,
                    Grouping = "3", DecimalPoint = ".", ThousandsSep = ",", Active = true, BuiltIn = true });

            if (!hasDefault && code == language)
            {
                row.IsDefault = true;
                db.Save(row, row.Version);
                hasDefault = true;
            }
            if (db.Rows<InterfacePack>().Any(p => p.LanguageId == row.Id)) continue;
            using var stream = typeof(LanguageSeed).Assembly.GetManifestResourceStream("InterfaceTexts.json")!;
            using var data = JsonDocument.Parse(stream);
            if (!data.RootElement.TryGetProperty(code, out var texts)) continue;
            var json = texts.GetRawText();
            db.Add(new InterfacePack { LanguageId = row.Id, Published = json, Draft = json });
            row.PublishedVersion = 1;
            db.Save(row, row.Version);
        }
    }
}

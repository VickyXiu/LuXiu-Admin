namespace LuXiu.Core;

/// <summary>内置语种种子。</summary>
[SeedOrder(30)]
public sealed class LanguageSeed(IConfiguration cfg) : IModuleSeed
{
    void IModuleSeed.Apply(Store main) => Apply(main, cfg);

    private const string Chinese = "zh-CN";
    private const string ChineseName = "简体中文";
    private const string LeftToRight = "LTR";

    internal static string DefaultCode(IConfiguration? cfg) =>
        cfg?["Localization:DefaultLanguageCode"]?.Trim() ?? Chinese;

    /// <summary>补齐内置语种及词条，提交后统一刷新当前租户的可用语种和发布版本。</summary>
    public static void Apply(Store db, IConfiguration cfg) => db.Atomic(() =>
    {
        var language = DefaultCode(cfg);
        var direction = cfg["Localization:DefaultLanguageDirection"]?.Trim() ?? LeftToRight;
        var defaultName = cfg["Localization:DefaultLanguageName"] == null ? ChineseName : cfg.RequiredText("Localization:DefaultLanguageName");
        if (language.Length < 2) throw new InvalidOperationException("Invalid Localization:DefaultLanguageCode.");
        if (direction is not ("LTR" or "RTL")) throw new InvalidOperationException("Invalid Localization:DefaultLanguageDirection.");
        var hasDefault = db.Rows<Language>().Any(l => l.IsDefault);
        var changed = false;
        foreach (var (code, name, format) in new[] {
            (language, defaultName, "yyyy-MM-dd"),
            (Chinese, ChineseName, "yyyy-MM-dd"), ("en-US", "English", "MM/dd/yyyy") }.DistinctBy(x => x.Item1))
        {
            var row = db.Rows<Language>().First(l => l.Code == code);
            if (row == null)
            {
                row = db.Add(new Language { Id = SeedId.For<Language>(code), Code = code, Name = name, IsoCode = code[..2], UrlCode = code,
                    Direction = code == language ? direction : LeftToRight, DateFormat = format, TimeFormat = "HH:mm:ss", WeekStart = 1,
                    Grouping = "3", DecimalPoint = ".", ThousandsSep = ",", Active = true, BuiltIn = true });
                changed = true;
            }

            if (!hasDefault && code == language)
            {
                row.IsDefault = true;
                db.Save(row, row.Version);
                hasDefault = true;
                changed = true;
            }
            if (row.BuiltIn) changed |= InterfacePackSeed.Apply(db, row);
        }
        return changed;
    });
}

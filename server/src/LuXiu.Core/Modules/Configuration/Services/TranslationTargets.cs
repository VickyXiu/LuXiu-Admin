namespace LuXiu.Core;

public sealed partial class LanguageService
{
    // 代管时超管自身的导航不受限，翻译目标仍须遵循目标企业的功能授权。
    private bool AllMenus => access.IsSystem && access.Super;
    private List<Menu> TranslationMenus => AllMenus ? db.Main.Rows<Menu>().ToList() : access.Grantable;
    private bool CanTranslateMenu(long id) => AllMenus || access.Grantable.Any(m => m.Id == id);

    internal IEnumerable<LangText> Texts()
    {
        var rows = Main.Effective<LangText>();
        if (AllMenus) return rows;
        var allowed = access.Grantable.Select(m => m.Id).ToHashSet();
        return rows.Where(t => t.EntityName != "SysMenu" || allowed.Contains(t.EntityId));
    }

    internal LangText Text(long id) => Texts().SingleOrDefault(t => t.Id == id) ?? throw Fault.Missing();

    internal TranslationMenuOption[] MenuOptions(string language) =>
        translations.Menus(TranslationMenus, language).OrderBy(m => m.SortNo).ThenBy(m => m.Id)
            .Select(m => new TranslationMenuOption(m.Id, m.ParentId, m.Title, m.SortNo)).ToArray();

    // 按当前页包含的目标类型批量解析，原始译文及其语种不参与目标名称的选择。
    internal void LabelTargets(IEnumerable<LangText> rows, string language, DictionaryService dictionaries)
    {
        foreach (var group in rows.GroupBy(t => t.EntityName))
        {
            var ids = group.Select(t => t.EntityId).ToHashSet();
            Dictionary<long, string> labels;
            switch (group.Key)
            {
                case "SysMenu":
                    var menus = TranslationMenus.Where(m => ids.Contains(m.Id)).ToList();
                    labels = translations.Menus(menus, language).ToDictionary(m => m.Id, m => m.Title);
                    break;
                case "SysDictType":
                    var types = dictionaries.Types().Where(t => ids.Contains(t.Id)).ToList();
                    translations.Types(types, language);
                    labels = types.ToDictionary(t => t.Id, t => t.Name);
                    break;
                case "SysDictData":
                    labels = dictionaries.ItemLabels(language, ids);
                    break;
                case "SysErrorCode":
                    var english = RequestLanguage.IsEnglish(language);
                    foreach (var text in group)
                        if (ErrorCatalog.All.TryGetValue(text.FieldName, out var error))
                            text.TargetLabel = english ? error.English : error.Chinese;
                    continue;
                default:
                    continue;
            }
            foreach (var text in group) text.TargetLabel = labels.GetValueOrDefault(text.EntityId);
        }
    }
}

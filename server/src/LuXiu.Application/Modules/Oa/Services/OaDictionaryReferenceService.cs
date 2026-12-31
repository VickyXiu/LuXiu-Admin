namespace LuXiu.Application;

internal sealed class OaDictionaryReferenceService : IDictionaryReferences
{
    public bool InUse(Store store, string code, string value) => code == OaFlowService.CategoryCode &&
        (store.Rows<OaDefinition>().Any(d => d.Category == value) ||
         store.Rows<OaVersion>().Any(v => v.Category == value));
}

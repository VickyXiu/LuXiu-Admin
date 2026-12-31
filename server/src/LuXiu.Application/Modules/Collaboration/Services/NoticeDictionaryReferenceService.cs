namespace LuXiu.Application;

internal sealed class NoticeDictionaryReferenceService : IDictionaryReferences
{
    public bool InUse(Store store, string code, string value) => code switch
    {
        "notice_type" => store.Rows<Notice>().Any(n => n.NoticeType == value),
        "notice_priority" => store.Rows<Notice>().Any(n => n.Priority == value),
        _ => false
    };
}

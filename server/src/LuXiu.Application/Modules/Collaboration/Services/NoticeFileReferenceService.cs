namespace LuXiu.Application;

internal sealed class NoticeFileReferenceService : IFileReference
{
    public bool InUse(Store store, long id) =>
        store.Rows<Notice>().Where(n => n.AttachmentFileIds != null)
            .Select(n => new Notice { AttachmentFileIds = n.AttachmentFileIds }).ToList()
            .Any(n => n.AttachmentFileIds?.Contains(id) == true);
}

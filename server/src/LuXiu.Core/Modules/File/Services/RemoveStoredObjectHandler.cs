namespace LuXiu.Core;

/// <summary>回收站清空与 CAP 消息同事务提交，外部删除只携带本域文件编号。</summary>
internal sealed record RemoveStoredObject(long FileId) : IExternalDelivery;

internal sealed class RemoveStoredObjectHandler(S3ObjectService objects) : IExternalDeliveryHandler<RemoveStoredObject>
{
    public async Task Deliver(Store store, RemoveStoredObject request, CancellationToken stop)
    {
        var row = store.Rows<FileObject>().ClearFilter<ISoftDelete>()
            .First(f => f.TenantId == store.Owner && f.Id == request.FileId && f.IsDeleted);
        if (row == null) return;
        var config = store.Get<StorageConfig>(row.StorageConfigId);
        LocalFileService.CheckKey(store.Owner, row.StoredKey);
        await objects.Delete(config, row.StoredKey, stop);
        await store.Db.Deleteable<FileObject>().Where(f => f.TenantId == store.Owner && f.Id == row.Id && f.IsDeleted)
            .ExecuteCommandAsync(stop);
    }
}

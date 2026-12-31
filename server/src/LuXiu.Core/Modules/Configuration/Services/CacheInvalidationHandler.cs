namespace LuXiu.Core;

internal sealed record CacheInvalidated : IDomainEvent;

internal sealed class CacheInvalidationHandler(IDictionaryRevision revision) : IEventHandler<CacheInvalidated>
{
    public void Handle(Store store, CacheInvalidated message) => revision.Invalidate(store.Owner);
}

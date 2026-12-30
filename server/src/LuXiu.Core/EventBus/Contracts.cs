namespace LuXiu.Core;

/// <summary>可序列化的领域事实。事件中只携带投递所需的最小数据。</summary>
public interface IDomainEvent;

/// <summary>在业务事务中登记待投递的领域事件。</summary>
public interface IEventPublisher
{
    /// <summary>保存事件，事务成功提交后再通知队列。</summary>
    void Publish<T>(Store store, T message) where T : IDomainEvent;

    /// <summary>在同一事务中登记延迟投递，等待期间不占用消费者或业务租约。</summary>
    void PublishAfter<T>(Store store, T message, TimeSpan delay) where T : IExternalDelivery;
}

/// <summary>在原事件所属的数据库作用域内处理事件。</summary>
public interface IEventHandler<in T> where T : IDomainEvent
{
    /// <summary>业务写入与消费幂等凭据共享本地事务。</summary>
    void Handle(Store store, T message);
}

/// <summary>需要在数据库事务外执行的投递。实现方负责按业务事件标识幂等处理。</summary>
public interface IExternalDelivery : IDomainEvent;

/// <summary>在消息所属数据域内异步执行外部投递。</summary>
public interface IExternalDeliveryHandler<in T> where T : IExternalDelivery
{
    /// <summary>业务记录包含独立投递历史，不向消息总线传输凭证。</summary>
    Task Deliver(Store store, T request, CancellationToken stop);
}

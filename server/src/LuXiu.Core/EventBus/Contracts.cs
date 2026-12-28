namespace LuXiu.Core;

/// <summary>可序列化的领域事实。事件中只携带投递所需的最小数据。</summary>
public interface IDomainEvent;

/// <summary>在业务事务中登记待投递的领域事件。</summary>
public interface IEventPublisher
{
    /// <summary>保存事件，事务成功提交后再通知队列。</summary>
    void Publish<T>(Store store, T message) where T : IDomainEvent;
}

/// <summary>在原事件所属的数据库作用域内处理事件。</summary>
public interface IEventHandler<in T> where T : IDomainEvent
{
    /// <summary>与出箱确认共享事务。对外部依赖的操作必须支持幂等重试。</summary>
    void Handle(Store store, T message);
}

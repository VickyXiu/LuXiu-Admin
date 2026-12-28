namespace LuXiu.Core;

/// <summary>仅在会话撤销或业务事务提交后通知客户端刷新。</summary>
public interface IRealtime
{
    /// <summary>通知指定会话退出。</summary>
    void Force(string sid, string reason);
    /// <summary>向受影响的会话发送未读数量及待办刷新信号。</summary>
    void Changed(Store store, IEnumerable<long> recipients, bool pending = true);
}

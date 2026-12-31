namespace LuXiu.Core;

/// <summary>宿主提供的运行日志补写和邮件投递操作。</summary>
public interface IHostJobs
{
    /// <summary>消费本机加密日志缓冲。</summary>
    void Replay(CancellationToken stop);
    /// <summary>执行待投递通知。</summary>
    Task Deliver(CancellationToken stop);
}

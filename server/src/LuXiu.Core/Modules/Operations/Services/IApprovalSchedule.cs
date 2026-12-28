namespace LuXiu.Core;

/// <summary>在当前调度租户中处理已超时的审批任务。</summary>
public interface IApprovalSchedule
{
    /// <summary>逐项执行超时动作，返回处理失败的数量。</summary>
    int Run(CancellationToken cancellation);
}

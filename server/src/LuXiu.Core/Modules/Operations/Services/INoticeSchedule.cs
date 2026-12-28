namespace LuXiu.Core;

/// <summary>公告发布任务，由协作模块实现。</summary>
public interface INoticeSchedule
{
    /// <summary>处理到期公告并返回失败次数。</summary>
    int Run(CancellationToken cancellation);
}

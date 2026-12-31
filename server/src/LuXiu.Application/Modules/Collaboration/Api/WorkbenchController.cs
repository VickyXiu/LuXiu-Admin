/// <summary>统一工作台接口。</summary>
[Route("api/v1/workbench")]
public sealed partial class WorkbenchController(WorkbenchService workbench) : Api
{
    /// <summary>获取身份、快捷入口、待办和提醒。</summary>
    [HttpGet("summary")]
    public Result<WorkSummary> Summary() => Send(workbench.Summary(RequestLanguage.Resolve(Request)));

    /// <summary>按业务分组统计去重后的待办。</summary>
    [HttpGet("pending-summary")]
    public Result<PendingSummary> Pending() => Send(workbench.Pending());

    /// <summary>保存本人的快捷菜单及顺序。</summary>
    [HttpPut("shortcuts")]
    public Result<List<Shortcut>> Shortcuts(ShortcutInput input) => Send(workbench.Shortcuts(RequestLanguage.Resolve(Request), input));
}

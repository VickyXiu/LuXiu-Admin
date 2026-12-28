namespace LuXiu.Application;

/// <summary>公告回执明细与确认统计。</summary>
/// <param name="Items">当前结果列表。</param>
/// <param name="Total">符合条件的总数。</param>
/// <param name="Page">页码，从1开始。</param>
/// <param name="PageSize">每页记录数。</param>
/// <param name="ConfirmedCount">已确认人数。</param>
/// <param name="ExpectedReceiptCount">应确认人数，无法确定时为空。</param>
public record ReceiptPage(List<NoticeReceipt> Items, int Total, int Page, int PageSize, int ConfirmedCount, int? ExpectedReceiptCount);

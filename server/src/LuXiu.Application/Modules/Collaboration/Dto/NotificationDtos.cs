namespace LuXiu.Application;

/// <summary>个人未读通知统计。</summary>
/// <param name="UnreadCount">未读通知数。</param>
public record UnreadSummary(int UnreadCount)
{
    /// <summary>各类未读数量。</summary>
    public Dictionary<string, int> ByCategory { get; init; } = [];
}

/// <summary>按分类批量标为已读，省略表示全部。</summary>
public record ReadFilter(string? Category);

/// <summary>标为已读的处理结果。</summary>
/// <param name="UpdatedCount">实际更新数量。</param>
public record ReadResult(int UpdatedCount);

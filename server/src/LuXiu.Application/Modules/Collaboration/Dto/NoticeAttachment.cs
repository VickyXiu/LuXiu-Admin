namespace LuXiu.Application;

/// <summary>公告附件的公开元数据。</summary>
public record NoticeAttachment(long Id, string OriginalName, long SizeBytes, string ContentType)
{
    /// <summary>附件显示顺序，从一开始。</summary>
    public int SortNo { get; init; }
    /// <summary>是否支持受控预览。</summary>
    public bool CanPreview { get; init; }
}

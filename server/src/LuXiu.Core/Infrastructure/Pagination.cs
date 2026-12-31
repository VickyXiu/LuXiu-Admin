namespace LuXiu.Core;

/// <summary>分页结果，包含当前页数据与符合条件的总数。</summary>
/// <param name="Items">当前结果列表。</param>
/// <param name="Total">符合条件的总数。</param>
/// <param name="PageNumber">当前页码。</param>
/// <param name="PageSize">每页记录数。</param>
public record Page<T>(List<T> Items, int Total, int PageNumber, int PageSize)
{
    /// <summary>当前页码。</summary>
    [System.Text.Json.Serialization.JsonPropertyName("page")]
    public int PageNumber { get; init; } = PageNumber;
}

/// <summary>通用分页、关键词与排序条件。</summary>
public class Query
{
    /// <summary>页码，从1开始。</summary>
    public int Page { get; set; } = 1;
    private int? requestedSize;
    /// <summary>每页记录数。省略时按当前租户生效值分页，受普通列表上限约束。</summary>
    public int PageSize { get => requestedSize.GetValueOrDefault(); set => requestedSize = value; }
    private int maximum;

    /// <summary>按接口选择分页上限，未指定页容量时应用环境默认值。</summary>
    public void ConfigureSize(int size, int maxSize)
    {
        PageSize = size;
        maximum = maxSize;
    }
    /// <summary>仅在请求未指定条数时，使用数据库中的分页设置。</summary>
    public void ConfigureSize(ParameterService parameters, int maxSize) =>
        ConfigureSize(requestedSize ?? parameters.DefaultPageSize(maxSize), maxSize);

    /// <summary>检索关键词。</summary>
    public string? Keyword { get; set; }
    /// <summary>排序字段。</summary>
    public string? SortBy { get; set; }
    /// <summary>排序方向，asc为升序，desc为降序。</summary>
    public string? SortOrder { get; set; }
    /// <summary>状态。</summary>
    public int? Status { get; set; }
    /// <summary>去除首尾空白的关键词。</summary>
    public string Text => Keyword?.Trim() ?? "";

    internal bool ExportAll { get; set; }

    private void Validate()
    {
        if (Page is < 1 or > 10_000_000) throw new Fault(ErrorCodes.PageInvalid, ("min", 1), ("max", 10_000_000));
        if ((!ExportAll || requestedSize.HasValue) && (PageSize < 1 || PageSize > maximum)) throw new Fault(ErrorCodes.PageSizeInvalid, ("min", 1), ("max", maximum));
        if (SortOrder is not (null or "" or "asc" or "desc")) throw new Fault(ErrorCodes.SortOrderInvalid);
    }

    /// <summary>计算分页范围。</summary>
    public Page<T> Slice<T>(IReadOnlyList<T> rows)
    {
        Validate();
        return new(rows.Skip((Page - 1) * PageSize).Take(PageSize).ToList(), rows.Count, Page, PageSize);
    }

    /// <summary>对内存结果分页。</summary>
    public Page<T> Memory<T>(IEnumerable<T> rows, string fallback) where T : EntityBase
    {
        Validate();
        var key = string.IsNullOrEmpty(SortBy) ? fallback : SortBy;
        var field = typeof(T).GetProperties().FirstOrDefault(p => p.Name.Equals(key, StringComparison.OrdinalIgnoreCase))
            ?? throw new Fault(ErrorCodes.SortFieldInvalid);
        var sorted = (SortOrder == "desc" ? rows.OrderByDescending(x => field.GetValue(x))
            : rows.OrderBy(x => field.GetValue(x))).ThenBy(x => x.Id).ToList();
        return new(sorted.Skip((Page - 1) * PageSize).Take(PageSize).ToList(), sorted.Count, Page, PageSize);
    }

    /// <summary>对数据库查询排序并分页。</summary>
    public Page<T> Read<T>(ISugarQueryable<T> query, string fallback = "id") where T : class, new()
    {
        Validate();
        string key = SortBy is null or "" ? fallback : SortBy;
        var property = typeof(T).GetProperties().FirstOrDefault(p => p.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
        var col = property?.GetCustomAttributes(typeof(SugarColumn), true).OfType<SugarColumn>().FirstOrDefault();
        if (col?.ColumnName == null || property!.IsDefined(typeof(System.Text.Json.Serialization.JsonIgnoreAttribute), true))
            throw new Fault(ErrorCodes.SortFieldInvalid);
        int count = 0;
        // MySQL 的秒级时间列可能同值，按同方向的雪花标识保证最新记录优先。
        var direction = SortOrder == "desc" ? " desc" : " asc";
        var order = col.ColumnName + direction + (col.ColumnName == "id" ? "" : ", id" + direction);
        if (ExportAll)
        {
            var all = query.OrderBy(order).Take(10001).ToList();
            if (all.Count > 10000) throw new Fault(ErrorCodes.ExportLimit);
            return new(all, all.Count, 1, all.Count);
        }
        var items = query.OrderBy(order).ToPageList(Page, PageSize, ref count);
        return new(items, count, Page, PageSize);
    }
}

using System.ComponentModel.DataAnnotations;

namespace LuXiu.Application;

/// <summary>打印模板纸张和布局参数。</summary>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="LayoutJson">hiprint getJson() 返回的模板对象序列化字符串，包含 panels。</param>
/// <param name="Category">分类。</param>
/// <param name="PaperSize">纸张规格。</param>
/// <param name="Orientation">纸张方向。</param>
/// <param name="Status">状态。</param>
/// <param name="Version">乐观锁版本号。</param>
public record PrintInput(string Code, string Name, string LayoutJson, string? Category = null,
    [Required] string? PaperSize = null, [Required] string? Orientation = null, [Required] int? Status = null, int? Version = null)
{
    /// <summary>限定真实渲染的数据来源。编辑时省略保留原绑定，显式 null 清除。</summary>
    public PrintBinding? Binding { get; init { field = value; BindingSpecified = true; } }
    internal bool BindingSpecified { get; private init; }
}

/// <summary>预览用示例值及可选草稿布局。</summary>
/// <param name="SampleData">预览使用的示例数据。</param>
/// <param name="LayoutJson">可选的临时 hiprint 布局，不写回草稿。</param>
/// <param name="RecordId">当前草稿绑定的单条业务记录 ID。</param>
/// <param name="Query">当前草稿绑定报表的查询条件。</param>
public record PreviewInput(Dictionary<string, JsonElement>? SampleData = null, string? LayoutJson = null,
    long? RecordId = null, ReportQuery? Query = null);

/// <summary>绑定 user、org、notice、file、report 或 oa。报表使用 ReportId，审批可限定 DefinitionId。</summary>
public record PrintBinding(string Type, long? ReportId = null, long? DefinitionId = null);

/// <summary>可打印的业务记录选项。</summary>
/// <param name="Value">提交给预览或正式打印的记录标识。</param>
/// <param name="Label">当前用户可读的业务名称。</param>
public sealed record PrintRecordOption([property: Required] string Value, [property: Required] string Label);

/// <summary>可绑定的真实业务字段。</summary>
public record PrintSource(string Type, string Name, long? ReportId, ReportField[] Fields, long? DefinitionId = null);

/// <summary>业务记录或已绑定报表查询，可指定当前模板的历史发布版本。</summary>
public record RenderInput(long? RecordId = null, ReportQuery? Query = null, long? VersionId = null);

/// <summary>打印画布、文本和系统变量约束。</summary>
public record PrintLimits(int MaxWidth, int MaxHeight, int MaxElements, int MaxTextLength, string[] SystemVariables);

/// <summary>已发布的 hiprint 布局和已授权的打印数据。报表明细位于 printData.rows。</summary>
public record PrintRender(long TemplateId, long VersionId, int PublishedVersion, string PaperSize, string Orientation,
    string LayoutJson, Dictionary<string, object?> PrintData, PrintBinding? Binding, ReportField[] Columns, int Total);

internal record PrintPage(string Code, string Name, string PaperSize, string Orientation);

/// <summary>打印布局和渲染结果。</summary>
/// <param name="TemplateId">打印模板标识。</param>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="PaperSize">纸张规格。</param>
/// <param name="Orientation">纸张方向。</param>
/// <param name="PublishedVersion">已发布版本号。</param>
/// <param name="LayoutJson">hiprint 模板 JSON 字符串。</param>
/// <param name="PrintData">合并系统变量、授权业务数据与预览示例的填充对象。</param>
/// <param name="Binding">当前草稿的数据绑定。</param>
/// <param name="PreviewedAt">预览生成时间。</param>
public record PrintPreview(long TemplateId, string Code, string Name, string PaperSize, string Orientation, int PublishedVersion,
    string LayoutJson, Dictionary<string, object?> PrintData, PrintBinding? Binding, DateTime PreviewedAt);

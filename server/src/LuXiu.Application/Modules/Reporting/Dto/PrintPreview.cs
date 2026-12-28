namespace LuXiu.Application;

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

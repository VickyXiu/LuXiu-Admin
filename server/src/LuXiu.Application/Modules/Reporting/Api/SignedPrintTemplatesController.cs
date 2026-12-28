/// <summary>已验签的应用入口，复用同域操作与校验。</summary>
public sealed partial class PrintTemplatesController
{
    /// <summary>开放接口，渲染打印模板。</summary>
    [HttpPost("/api/v1/open/print-templates/{id:long}/render"), OpenScope("prints.render")]
    public Result<PrintRender> OpenPrintsRender(long id, RenderInput input)
        => Render(id, input);
}

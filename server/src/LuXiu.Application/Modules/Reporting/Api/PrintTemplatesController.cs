/// <summary>打印模板接口。</summary>
[Route("api/v1/print-templates")]
public sealed partial class PrintTemplatesController(Templates service, Access access) : Api
{
    /// <summary>分页查询打印模板。</summary>
    [HttpGet, RequirePermission("print.view")]
    public Result<Page<PrintTemplate>> List([FromQuery] Query q, string? category) => Send(service.List(q, category));
    /// <summary>查看模板布局与发布版本。</summary>
    [HttpGet("{id:long}"), RequirePermission("print.view")]
    public Result<PrintTemplate> Detail(long id) => Send(access.Current.Get<PrintTemplate>(id));
    /// <summary>新增打印模板。</summary>
    [HttpPost, RequirePermission("print.manage")]
    public Result<PrintTemplate> Create(PrintInput input) => Send(service.Save(null, input));
    /// <summary>更新打印模板草稿。</summary>
    [HttpPut("{id:long}"), RequirePermission("print.manage")]
    public Result<PrintTemplate> Update(long id, PrintInput input) => Send(service.Save(id, input));
    /// <summary>删除打印模板。</summary>
    [HttpDelete("{id:long}"), RequirePermission("print.manage")]
    public Result<bool> Delete(long id)
    {
        var row = access.Current.Get<PrintTemplate>(id);
        Templates.Active(row);
        row.Code = "deleted-" + id;
        access.Current.Remove(row);
        return Done();
    }
    /// <summary>发布模板并保存版本快照。</summary>
    [HttpPost("{id:long}/publish"), RequirePermission("print.manage")]
    public Result<PrintTemplate> Publish(long id) => Send(service.Publish(id));
    /// <summary>查询模板发布历史。</summary>
    [HttpGet("{id:long}/versions"), RequirePermission("print.view")]
    public Result<Page<PrintTemplateVersion>> Versions(long id, [FromQuery] Query q) => Send(service.Versions(id, q));
    /// <summary>解析 hiprint 草稿布局、绑定数据和预览示例。</summary>
    [HttpPost("{id:long}/preview"), RequirePermission("print.view")]
    public Result<PrintPreview> Preview(long id, PreviewInput? input = null) => Send(service.Preview(id, input, RequestLanguage.Resolve(Request)));

    /// <summary>读取租户打印画布限制和系统变量。</summary>
    [HttpGet("limits"), RequirePermission("print.view", "print.manage")]
    public Result<PrintLimits> Limits() => Send(service.Limits());

    /// <summary>列出当前用户可绑定的业务字段和报表。</summary>
    [HttpGet("bindings"), RequirePermission("print.view", "print.manage")]
    public Result<PrintSource[]> Bindings() => Send(service.Bindings(English));

    /// <summary>按草稿或指定发布版本的绑定分页搜索当前用户可打印的业务记录。</summary>
    [HttpGet("{id:long}/record-options"), RequirePermission("print.view")]
    public Result<Page<PrintRecordOption>> RecordOptions(long id, [FromQuery] Query q, long? versionId = null) =>
        Send(service.RecordOptions(id, versionId, q));

    /// <summary>获取已发布的 hiprint 快照及授权打印数据。</summary>
    [HttpPost("{id:long}/render"), RequirePermission("print.view")]
    public Result<PrintRender> Render(long id, RenderInput input) => Send(service.Render(id, input, RequestLanguage.Resolve(Request)));

    /// <summary>退役模板并保留发布历史。</summary>
    [HttpPost("{id:long}/retire"), RequirePermission("print.manage")]
    public Result<PrintTemplate> Retire(long id) => Send(service.Retire(id));
}

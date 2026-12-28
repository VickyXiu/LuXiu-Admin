/// <summary>表单设计接口。</summary>
[Route("api/v1/form-schemas")]
public sealed class FormSchemasController(FormSchemas service, Access access) : Api
{
    /// <summary>分页查询表单定义。</summary>
    [HttpGet, RequirePermission("ops.view")]
    public Result<Page<FormSchema>> List([FromQuery] Query q) => Send(service.Forms(q));
    /// <summary>读取表单及其结构。</summary>
    [HttpGet("{id:long}"), RequirePermission("ops.view")]
    public Result<FormSchema> Detail(long id) => Send(access.Current.Get<FormSchema>(id));
    /// <summary>创建表单定义。</summary>
    [HttpPost, RequirePermission("ops.manage")]
    public Result<FormSchema> Create(FormInput input) => Send(service.SaveForm(null, input));
    /// <summary>修改表单结构。</summary>
    [HttpPut("{id:long}"), RequirePermission("ops.manage")]
    public Result<FormSchema> Update(long id, FormInput input) => Send(service.SaveForm(id, input));
    /// <summary>删除表单定义。</summary>
    [HttpDelete("{id:long}"), RequirePermission("ops.manage")]
    public Result<bool> Delete(long id)
    {
        var row = access.Current.Get<FormSchema>(id);
        row.Code = "deleted-" + id;
        access.Current.Remove(row);
        return Done();
    }
    /// <summary>发布当前表单版本。</summary>
    [HttpPost("{id:long}/publish"), RequirePermission("ops.manage")]
    public Result<FormSchema> Publish(long id) => Send(service.PublishForm(id));
}

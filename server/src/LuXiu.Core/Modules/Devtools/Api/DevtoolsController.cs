/// <summary>代码生成接口。</summary>
[Route("api/v1/devtools")]
public sealed class DevtoolsController(DevelopmentTools tools) : Api
{
    /// <summary>获取主库表及列元数据。</summary>
    [HttpGet("tables"), RequirePermission("ops.view")]
    public Result<List<TableMetadata>> Tables(string? keyword) => Send(tools.Tables(keyword));
    /// <summary>预览后端与前端代码文件。</summary>
    [HttpPost("codegen/preview"), RequirePermission("ops.manage")]
    public Result<CodePreview> Preview(CodegenInput input) => Send(tools.Preview(input));
    private const string Manage = "ops.manage";
    /// <summary>查看当前环境的生成器开关。</summary>
    [HttpGet("codegen/status"), RequirePermission("ops.view")]
    public Result<GeneratorStatus> Status() => Send(tools.Status());
    /// <summary>筛选未导入物理表。</summary>
    [HttpGet("codegen/db-tables"), RequirePermission(Manage)]
    public Result<List<TableMetadata>> Available(string? keyword) => Send(tools.Available(keyword));
    /// <summary>查询已导入的生成配置。</summary>
    [HttpGet("codegen/tables"), RequirePermission(Manage)]
    public Result<Page<GeneratorTable>> Imported([FromQuery] Query query) => Send(tools.Imported(query));
    /// <summary>导入物理表和字段。</summary>
    [HttpPost("codegen/tables/import"), RequirePermission(Manage)]
    public Result<GeneratorTable> Import(TableImport input) => Send(tools.Import(input));
    /// <summary>查询表配置及物理列。</summary>
    [HttpGet("codegen/tables/{id:long}"), RequirePermission(Manage)]
    public Result<GeneratorDetail> Detail(long id) => Send(tools.Detail(id));
    /// <summary>保存模板、字段及关联配置。</summary>
    [HttpPut("codegen/tables/{id:long}"), RequirePermission(Manage)]
    public Result<GeneratorTable> Save(long id, CodegenInput input) => Send(tools.Save(id, input));
    /// <summary>按物理结构增删列并保留字段精调。</summary>
    [HttpPost("codegen/tables/{id:long}/sync"), RequirePermission(Manage)]
    public Result<GeneratorTable> Sync(long id, [FromQuery] int? version) => Send(tools.Sync(id, version));
    /// <summary>移除导入配置，保留物理表。</summary>
    [HttpDelete("codegen/tables/{id:long}"), RequirePermission(Manage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Delete(long id) { tools.Delete(id); return NoContent(); }
    /// <summary>按保存的版本生成全部文件。</summary>
    [HttpGet("codegen/tables/{id:long}/preview"), RequirePermission(Manage)]
    public Result<CodePreview> Preview(long id) => Send(tools.Generate(id));
    /// <summary>下载与预览同源的 UTF-8 代码包。</summary>
    [HttpGet("codegen/tables/{id:long}/download"), RequirePermission(Manage)]
    [Produces("application/zip"), ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public FileContentResult Download(long id) => File(tools.Download(id), "application/zip", $"code-{id}.zip");
}

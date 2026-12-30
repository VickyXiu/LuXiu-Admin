using System.IO.Compression;
using System.Text;

namespace LuXiu.Core;

/// <summary>导入主库元数据，管理配置，不对物理表执行 DDL。</summary>
public sealed partial class DevelopmentTools
{
    /// <summary>环境与显式开关共同决定可用性。</summary>
    public GeneratorStatus Status() => new(Enabled(config, environment.EnvironmentName));

    private Store Catalog => Status().Enabled ? db.Context : throw Fault.Denied();

    /// <summary>未导入的物理表。</summary>
    public List<TableMetadata> Available(string? keyword)
    {
        var known = Catalog.Rows<GeneratorTable>().Select(t => t.TableName).ToList().ToHashSet();
        return Tables(keyword).Where(t => !known.Contains(t.TableName)).ToList();
    }

    /// <summary>按表名检索保存的生成配置。</summary>
    public Page<GeneratorTable> Imported(Query q) => q.Read(Catalog.Rows<GeneratorTable>()
        .WhereIF(q.Text != "", t => t.TableName.Contains(q.Text)));

    private TableMetadata Physical(string name) => Tables(Required(name, 128)).SingleOrDefault(t => t.TableName == name)
        ?? throw new Fault(ErrorCodes.CodegenTableInvalid);

    private static string Pascal(string name) => string.Concat(name.Split('_', StringSplitOptions.RemoveEmptyEntries)
        .Select(s => char.ToUpperInvariant(s[0]) + s[1..]));

    private string DefaultOption(string code)
    {
        var type = Catalog.Rows<DictType>().First(t => t.Code == code && t.Status == 1)
            ?? throw new Fault(ErrorCodes.CodegenFieldInvalid);
        var option = Catalog.Rows<DictItem>().First(i => i.DictTypeId == type.Id && i.Status == 1 && i.IsDefault);
        return option?.Value ?? throw new Fault(ErrorCodes.CodegenFieldInvalid);
    }

    private ColumnInput[] Merge(TableMetadata table, ColumnInput[] previous)
    {
        var columns = table.Columns.ToDictionary(c => c.ColumnName);
        var result = previous.Where(c => columns.Remove(c.ColumnName)).ToList();
        if (columns.Count == 0) return result.ToArray();
        var control = DefaultOption("codegen_control_type");
        var query = DefaultOption("codegen_query_type");
        var list = settings.Number("codegen.in_list") == 1;
        var form = settings.Number("codegen.in_form") == 1;
        foreach (var c in columns.Values)
            result.Add(new(c.ColumnName, Pascal(c.ColumnName), control, query, list,
                form && !c.IsPrimaryKey && !Reserved(c.ColumnName)));
        return result.ToArray();
    }

    /// <summary>创建配置，表名唯一。</summary>
    public GeneratorTable Import(TableImport request)
    {
        var table = Physical(request.TableName);
        if (Catalog.Rows<GeneratorTable>().Any(x => x.TableName == table.TableName)) throw Fault.Conflict();
        if (request.TemplateCategory != "CRUD") throw new Fault(ErrorCodes.CodegenFieldInvalid);
        var input = new CodegenInput(table.TableName, Pascal(table.TableName), Required(request.ModuleName, 64),
            Merge(table, []), request.TemplateCategory);
        PrepareSource(input);
        return Catalog.Add(new GeneratorTable { TableName = table.TableName, Definition = JsonSerializer.Serialize(input) });
    }

    /// <summary>显示当前物理结构和保存的配置。</summary>
    public GeneratorDetail Detail(long id)
    {
        var row = Catalog.Get<GeneratorTable>(id);
        return new(row, Physical(row.TableName));
    }

    private (CodegenInput Input, CodegenInput? Child, GeneratorSource Source, GeneratorSource? Detail) Validate(CodegenInput input)
    {
        var source = PrepareSource(input);
        bool Has(string? key) => input.Columns.Any(c => c.ColumnName == key);
        var clean = input with { SubTableName = null, SubTableFkName = null, Version = null,
            TreeCodeColumn = null, TreeParentCodeColumn = null, TreeNameColumn = null };
        if (input.TemplateCategory == "CRUD") return (clean, null, source, null);
        if (input.TemplateCategory == "TREE" && !Reserved(input.TreeParentCodeColumn!) && Has(input.TreeCodeColumn) && Has(input.TreeParentCodeColumn) &&
            Has(input.TreeNameColumn) && input.TreeCodeColumn != input.TreeParentCodeColumn)
            return (clean with { TreeCodeColumn = input.TreeCodeColumn, TreeParentCodeColumn = input.TreeParentCodeColumn,
                TreeNameColumn = input.TreeNameColumn }, null, source, null);
        if (input.TemplateCategory == "SUB" && input.SubTableName != input.TableName && input.SubTableName != null)
        {
            var child = Catalog.Rows<GeneratorTable>().First(t => t.TableName == input.SubTableName)?.Config;
            if (child != null && child.EntityName != input.EntityName && child.Columns.Any(c => c.ColumnName == input.SubTableFkName)
                && !Reserved(input.SubTableFkName!) && child.Columns.Any(c => c.ColumnName == "tenant_id") == Has("tenant_id"))
            {
                var detail = PrepareSource(child with { ModuleName = input.ModuleName });
                var fk = Physical(child.TableName).Columns.Single(c => c.ColumnName == input.SubTableFkName);
                if (!fk.IsPrimaryKey && PropertyType(fk).TrimEnd('?') == "long" &&
                    child.Columns.Any(c => c.ColumnName == "id") && !References(child.TableName, input.TableName))
                    return (clean with { SubTableName = child.TableName, SubTableFkName = fk.ColumnName }, child, source, detail);
            }
        }
        throw new Fault(ErrorCodes.CodegenFieldInvalid);
    }

    private bool References(string name, string target)
    {
        var seen = new HashSet<string>();
        while (seen.Add(name))
        {
            if (name == target) return true;
            var child = Catalog.Rows<GeneratorTable>().First(t => t.TableName == name)?.SubTableName;
            if (child == null) return false;
            name = child;
        }
        return true;
    }

    /// <summary>按版本保存，保护已被引用的明细列。</summary>
    public GeneratorTable Save(long id, CodegenInput input) => Catalog.Atomic(() =>
    {
        var row = Catalog.Get<GeneratorTable>(id);
        if (input.Version != row.Version) throw Fault.Conflict();
        if (input.TableName != row.TableName || input.Columns?.Length != Physical(row.TableName).Columns.Count ||
            input.Columns.Any(c => c == null || Reserved(c.ColumnName) && c.PropertyName != Pascal(c.ColumnName)))
            throw new Fault(ErrorCodes.CodegenFieldInvalid);
        var clean = Validate(input).Input;
        foreach (var parent in Catalog.Rows<GeneratorTable>().Where(x => x.SubTableName == row.TableName).ToList())
            if (!clean.Columns.Any(c => c.ColumnName == parent.Config.SubTableFkName) || clean.EntityName == parent.Config.EntityName)
                throw new Fault(ErrorCodes.GeneratorReference);
        row.Definition = JsonSerializer.Serialize(clean);
        row.SubTableName = clean.SubTableName;
        return Catalog.Save(row, input.Version);
    });

    /// <summary>按列名合并字段变动，保留精调和顺序。</summary>
    public GeneratorTable Sync(long id, int? version)
    {
        var (row, meta) = Detail(id);
        return Save(id, row.Config with { Columns = Merge(meta, row.Config.Columns), Version = version ?? row.Version });
    }

    /// <summary>只删除无引用的元数据。</summary>
    public void Delete(long id) => Catalog.Atomic(() =>
    {
        var row = Catalog.Get<GeneratorTable>(id);
        if (Catalog.Rows<GeneratorTable>().Any(t => t.SubTableName == row.TableName))
            throw new Fault(ErrorCodes.GeneratorReference);
        if (Catalog.Db.Deleteable<GeneratorTable>().Where(t => t.Id == id && t.Version == row.Version).ExecuteCommand() != 1)
            throw Fault.Conflict();
        return true;
    });

    /// <summary>保留原有即时预览入口，支持树与主子配置。</summary>
    public CodePreview Preview(CodegenInput input)
    {
        if (input.TemplateCategory != "CRUD") return Render(input);
        var source = PrepareSource(input);
        return new([source.Model, source.Service, source.Controller, VuePage(input, source.Fields)]);
    }

    /// <summary>根据已保存的配置生成整套文件。</summary>
    public CodePreview Generate(long id) => Render(Catalog.Get<GeneratorTable>(id).Config);

    /// <summary>直接打包预览内容，不添加字节序标记。</summary>
    public byte[] Download(long id)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, true))
            foreach (var file in Generate(id).Files)
            {
                using var stream = archive.CreateEntry(file.Path).Open();
                stream.Write(Encoding.UTF8.GetBytes(file.Content));
            }
        return output.ToArray();
    }
}

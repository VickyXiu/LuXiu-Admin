using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;
using System.IO.Compression;
using System.Text;
using Scriban;
using Scriban.Runtime;

namespace LuXiu.Core;

/// <summary>业务代码预览。</summary>
public sealed class DevtoolsService(Database db, ISchemaPlan plan, IConfiguration config, IHostEnvironment environment, RuntimeSettingService settings)
{
    private static readonly Dictionary<string, HashSet<string>> Types = new Dictionaries().HasData()
        .Where(t => t.Code.StartsWith("codegen_")).ToDictionary(t => t.Code, t => t.Options.Select(o => o.Value).ToHashSet());

    /// <summary>仅允许在非生产环境显式开启表结构读取和代码预览。</summary>
    public static bool Enabled(IConfiguration settings, string environmentName) =>
        !string.Equals(environmentName, Environments.Production, StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(environmentName, "prod", StringComparison.OrdinalIgnoreCase) &&
        settings["Codegen:Enabled"] != null && settings.Switch("Codegen:Enabled");

    /// <summary>读取当前库的物理表列，内置表的说明使用最新实体文档。</summary>
    public List<TableMetadata> Tables(string? keyword)
    {
        if (!Enabled(config, environment.EnvironmentName)) throw Fault.Denied();
        var database = db.Context.Db;
        var meta = database.DbMaintenance;
        var models = plan.ExpectedTables(Equals(database.CurrentConnectionConfig.ConfigId, Store.MainConfigId)).Select(t => database.EntityMaintenance.GetEntityInfo(t))
            .ToDictionary(t => t.DbTableName, StringComparer.OrdinalIgnoreCase);
        return meta.GetTableInfoList(false).Where(t => GeneratorPolicy.Identifier.IsMatch(t.Name) &&
                !t.Name.StartsWith("sqlite_", StringComparison.OrdinalIgnoreCase) &&
                t.Name.Contains(keyword?.Trim() ?? "", StringComparison.OrdinalIgnoreCase))
            .OrderBy(t => t.Name, StringComparer.Ordinal).Select(t =>
            {
                var model = models.GetValueOrDefault(t.Name);
                var columns = meta.GetColumnInfosByTableName(t.Name, false).Select(c =>
                {
                    var field = model?.Columns.FirstOrDefault(f => !f.IsIgnore &&
                        string.Equals(f.DbColumnName ?? f.PropertyName, c.DbColumnName, StringComparison.OrdinalIgnoreCase));
                    return new ColumnMetadata(c.DbColumnName, c.DataType, c.IsNullable, c.IsPrimarykey,
                        field?.ColumnDescription ?? c.ColumnDescription ?? "");
                }).ToList();
                return new TableMetadata(t.Name, model?.TableDescription ?? t.Description ?? "", columns);
            }).ToList();
    }

    private static string PropertyType(ColumnMetadata c) => (c.DataType.ToLowerInvariant() switch
    {
        "bigint" or "integer" or "int8" => "long",
        "int" or "int4" or "smallint" => "int",
        "bit" or "bool" or "boolean" => "bool",
        "decimal" or "numeric" => "decimal",
        "real" or "double" or "float" => "double",
        "date" or "datetime" or "timestamp" => "DateTime",
        _ => "string"
    }) + (c.IsNullable ? "?" : "");

    private sealed record Property(string Column, string Name, string Type, bool Primary, bool Hidden, bool Editable);
    private sealed record PageField(string Prop, string Label, string ControlType, string QueryType, bool InList,
        bool InForm, bool Reference);
    private sealed record GeneratorSource(Property[] Properties, PageField[] Fields, bool Tenant, bool SoftDelete);

    /// <summary>按物理列校验映射，共用同一份后端模型和可见字段配置。</summary>
    private GeneratorSource PrepareSource(CodegenInput input)
    {
        var table = Tables(Required(input.TableName, 128)).SingleOrDefault(t => t.TableName == input.TableName)
            ?? throw new Fault(ErrorCodes.CodegenTableInvalid);
        var entity = input.EntityName;
        var module = input.ModuleName;
        if (string.IsNullOrEmpty(entity) || string.IsNullOrEmpty(module) || !GeneratorPolicy.Identifier.IsMatch(entity) || !Regex.IsMatch(module, @"\A[A-Za-z][A-Za-z0-9_-]{0,63}\z") ||
            input.Columns == null || input.Columns.Length == 0 || input.Columns.Length > table.Columns.Count)
            throw new Fault(ErrorCodes.CodegenFieldInvalid);
        var fields = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { entity };
        var names = new HashSet<string>();
        var properties = new List<Property>();
        var hiddenColumns = plan.ExpectedTables(true)
            .Where(t => t.GetCustomAttributes(typeof(SugarTable), false).OfType<SugarTable>().Any(a => a.TableName == table.TableName))
            .SelectMany(t => t.GetProperties())
            .Where(p => p.IsDefined(typeof(System.Text.Json.Serialization.JsonIgnoreAttribute), true))
            .SelectMany(p => p.GetCustomAttributes(typeof(SugarColumn), true).OfType<SugarColumn>())
            .Where(c => !c.IsIgnore).Select(c => c.ColumnName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var col in input.Columns)
        {
            var meta = table.Columns.FirstOrDefault(c => c.ColumnName == col?.ColumnName);
            if (col == null || meta == null || !GeneratorPolicy.Identifier.IsMatch(col.ColumnName) || !names.Add(col.ColumnName) ||
                string.IsNullOrEmpty(col.PropertyName) || !GeneratorPolicy.Identifier.IsMatch(col.PropertyName) || !fields.Add(col.PropertyName) ||
                !Types["codegen_control_type"].Contains(col.ControlType) || !Types["codegen_query_type"].Contains(col.QueryType))
                throw new Fault(ErrorCodes.CodegenFieldInvalid);
            if (Regex.IsMatch(col.ColumnName, "password|secret|token|connection|security_stamp|encrypted|hash|access_key|payload|changes_json|^ip$", RegexOptions.IgnoreCase))
                hiddenColumns.Add(col.ColumnName);
            var hidden = hiddenColumns.Contains(col.ColumnName);
            properties.Add(new(col.ColumnName, col.PropertyName, PropertyType(meta), meta.IsPrimaryKey, hidden,
                !hidden && !Reserved(col.ColumnName) && !meta.IsPrimaryKey && Present(col.InForm)));
        }
        var pageFields = input.Columns.Where(c => !hiddenColumns.Contains(c.ColumnName) && !Reserved(c.ColumnName))
            .Select(c =>
            {
                var column = table.Columns.Single(m => m.ColumnName == c.ColumnName);
                var label = string.IsNullOrWhiteSpace(column.ColumnComment) ? c.PropertyName : column.ColumnComment.TrimEnd('。');
                return new PageField(JsonNamingPolicy.CamelCase.ConvertName(c.PropertyName), label, c.ControlType,
                    c.QueryType, Present(c.InList) && !column.IsPrimaryKey, Present(c.InForm) && !column.IsPrimaryKey,
                    c.ColumnName.EndsWith("_id", StringComparison.OrdinalIgnoreCase));
            }).ToArray();
        return new([.. properties], pageFields, table.Columns.Any(c => c.ColumnName == "tenant_id"),
            table.Columns.Any(c => c.ColumnName == "is_deleted"));
    }

    #region 代码生成目录

    // 导入主库元数据，管理配置，不对物理表执行 DDL。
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

    private string DefaultOption(string code) =>
        DictionaryService.EnabledOption(Catalog, code, null)?.Value ?? throw new Fault(ErrorCodes.CodegenFieldInvalid);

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
    public CodePreview Preview(CodegenInput input) => Render(input, input.TemplateCategory == "CRUD");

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

    #endregion

    #region 代码生成模板

    // 只渲染随程序集发布的可信模板，请求中的标识符和字段说明始终作为数据传入。
    private static readonly HashSet<string> CommonColumns = typeof(EntityBaseTenant).GetProperties()
        .SelectMany(p => p.GetCustomAttributes(typeof(SugarColumn), true).Cast<SugarColumn>())
        .Select(c => c.ColumnName).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static bool Reserved(string key) => CommonColumns.Contains(key);

    private static readonly IReadOnlyDictionary<string, Template> Templates = LoadTemplates();

    private static Dictionary<string, Template> LoadTemplates()
    {
        const string prefix = "LuXiu.Templates.";
        var assembly = typeof(DevtoolsService).Assembly;
        var templates = new Dictionary<string, Template>(StringComparer.Ordinal);
        foreach (var resource in assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal)))
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!);
            var template = Template.Parse(reader.ReadToEnd(), resource);
            if (template.HasErrors) throw new InvalidOperationException(string.Join(Environment.NewLine, template.Messages));
            templates.Add(resource[prefix.Length..], template);
        }
        return templates;
    }

    private static string Fill(string name, object data)
    {
        var context = new TemplateContext { StrictVariables = true, MemberRenamer = member => member.Name };
        var globals = new ScriptObject();
        globals.Import(data, renamer: context.MemberRenamer);
        context.PushGlobal(globals);
        return Templates[name].Render(context);
    }

    private sealed record ModelShape(string Name, string Table, bool Tenant, bool Audited, bool Versioned,
        bool SoftDelete, Property[] Properties);

    private static ModelShape Describe(CodegenInput input, GeneratorSource source, bool writable, string? foreignKey = null)
    {
        bool Has(string column) => input.Columns.Any(c => c.ColumnName == column);
        var audit = CommonColumns.Where(c => c != "tenant_id").All(Has);
        var properties = source.Properties.Where(p => !writable || !Reserved(p.Column) ||
                !audit && p.Column is not ("id" or "version" or "tenant_id" or "is_deleted"))
            .Select(p => p.Column == foreignKey ? p with { Editable = false } : p).ToArray();
        return new(input.EntityName, input.TableName, source.Tenant, audit, Has("version"), source.SoftDelete, properties);
    }

    private CodePreview Render(CodegenInput raw, bool previewOnly = false)
    {
        var (input, child, source, detailSource) = Validate(raw);
        var entity = input.EntityName;
        var module = input.ModuleName;
        var ns = "LuXiu.Generated.@" + module.Replace('-', '_');
        var tree = input.TemplateCategory == "TREE";
        var writable = !previewOnly && input.Columns.Any(c => c.ColumnName == "id");
        if (!writable && (tree || child != null)) throw new Fault(ErrorCodes.CodegenFieldInvalid);
        static string Prop(CodegenInput cfg, string? name) => Reserved(name!) ? Pascal(name!) :
            cfg.Columns.Single(c => c.ColumnName == name).PropertyName;
        var key = tree ? Prop(input, input.TreeCodeColumn) : "";
        var parent = tree ? Prop(input, input.TreeParentCodeColumn) : "";
        var label = tree ? Prop(input, input.TreeNameColumn) : "";
        var fk = child == null ? "" : Prop(child, input.SubTableFkName);
        var model = Describe(input, source, writable);
        var detail = child == null ? null : Describe(child, detailSource!, writable, input.SubTableFkName);
        var models = detail == null ? new[] { model } : [model, detail];
        var data = new { ns, module, entity, model, detail, models, writable, tree, key, parent, label, fk,
            sort = input.Columns[0].PropertyName };
        var path = $"server/{module}/{entity}";
        var treeParent = JsonNamingPolicy.CamelCase.ConvertName(parent);
        var fields = source.Fields.Select(f => tree && f.Prop == treeParent ? f with { ControlType = "TreeSelector" } : f);
        var details = detailSource?.Fields.Where(f => f.InForm && f.Prop != JsonNamingPolicy.CamelCase.ConvertName(fk));
        var page = Fill("Page.vue.sbn", new
        {
            tree, sub = child != null, treeKey = JsonNamingPolicy.CamelCase.ConvertName(key), treeParent,
            fields = JsonSerializer.Serialize(fields, JsonSerializerOptions.Web),
            details = JsonSerializer.Serialize(details, JsonSerializerOptions.Web)
        });
        var files = new List<CodeFile>
        {
            new(path + ".cs", "csharp", Fill("Model.cs.sbn", data)),
            new(path + "Service.cs", "csharp", Fill("Service.cs.sbn", data)),
            new(path + "Controller.cs", "csharp", Fill("Controller.cs.sbn", data)),
            new($"web/src/modules/{module}/pages/{entity}Page.vue", "vue", page)
        };
        if (!writable) return new([.. files]);
        if (detail != null) files.Add(new($"server/{module}/{detail.Name}.cs", "csharp",
            Fill("Model.cs.sbn", new { ns, model = detail, writable })));
        files.Add(new(path + "Repository.cs", "csharp", Fill("Repository.cs.sbn", data)));
        files.Add(new(path + "Module.cs", "csharp", Fill("Module.cs.sbn", data)));
        files.Add(new(path + ".menu.json", "json", JsonSerializer.Serialize(new
        {
            code = module + "." + entity, routePath = "/" + module + "/" + entity, title = entity, menuType = "ROUTE",
            superAdminOnly = false, permissionCode = module + ".view",
            buttons = new[] { new { code = module + "." + entity + ".manage", permissionCode = module + ".manage" } }
        }, JsonSerializerOptions.Web)));
        return new([.. files]);
    }

    #endregion
}

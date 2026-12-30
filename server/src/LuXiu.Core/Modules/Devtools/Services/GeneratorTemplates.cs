using Scriban;
using Scriban.Runtime;

namespace LuXiu.Core;

/// <summary>只渲染随程序集发布的可信模板，请求中的标识符和字段说明始终作为数据传入。</summary>
public sealed partial class DevelopmentTools
{
    private static readonly HashSet<string> CommonColumns = typeof(EntityBaseTenant).GetProperties()
        .SelectMany(p => p.GetCustomAttributes(typeof(SugarColumn), true).Cast<SugarColumn>())
        .Select(c => c.ColumnName).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static bool Reserved(string key) => CommonColumns.Contains(key);

    private static readonly IReadOnlyDictionary<string, Template> Templates = LoadTemplates();

    private static Dictionary<string, Template> LoadTemplates()
    {
        const string prefix = "LuXiu.Templates.";
        var assembly = typeof(DevelopmentTools).Assembly;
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
            new($"web/src/modules/{module}/{entity}Page.vue", "vue", page)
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
}

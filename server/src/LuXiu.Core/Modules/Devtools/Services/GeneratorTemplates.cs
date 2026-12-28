namespace LuXiu.Core;

/// <summary>为采用平台审计基类的表生成租户过滤、树约束及主子事务。</summary>
public sealed partial class DevelopmentTools
{
    private static readonly HashSet<string> CommonColumns = typeof(EntityBaseTenant).GetProperties()
        .SelectMany(p => p.GetCustomAttributes(typeof(SugarColumn), true).Cast<SugarColumn>())
        .Select(c => c.ColumnName).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static bool Reserved(string key) => CommonColumns.Contains(key);

    private CodePreview Render(CodegenInput raw)
    {
        var (input, child) = Validate(raw);
        var files = BasePreview(input).Files.ToList();
        var entity = input.EntityName;
        var module = input.ModuleName;
        var ns = "LuXiu.Generated.@" + module.Replace('-', '_');
        var tenant = input.Columns.Any(c => c.ColumnName == "tenant_id");
        var tree = input.TemplateCategory == "TREE";
        bool Has(CodegenInput cfg, string key) => cfg.Columns.Any(c => c.ColumnName == key);
        bool HasBase(CodegenInput cfg) => CommonColumns.Where(name => name != "tenant_id").All(name => Has(cfg, name));
        string Prop(CodegenInput cfg, string? name) => Reserved(name!) ? Pascal(name!) :
            cfg.Columns.Single(c => c.ColumnName == name).PropertyName;
        string JsonProp(string? name) => JsonNamingPolicy.CamelCase.ConvertName(Prop(input, name));
        var childName = child?.EntityName;
        var fk = child == null ? "" : Prop(child, input.SubTableFkName);

        (CodeFile Model, string Assignments) Model(CodegenInput cfg, string to, string from)
        {
            var file = BasePreview(cfg with { ModuleName = module }).Files[0];
            var lines = file.Content.Split('\n');
            var properties = new List<string>();
            var assignments = new List<string>();
            var basis = tenant ? "EntityBaseTenant" : "EntityBase";
            var auditable = HasBase(cfg);
            if (!auditable)
            {
                basis = "EntityBaseId";
                if (tenant)
                {
                    basis += ", ITenantIdFilter";
                    properties.Add("    [SugarColumn(ColumnName = \"tenant_id\")] public long TenantId { get; set; }");
                }
                if (Has(cfg, "is_deleted"))
                {
                    basis += ", ISoftDelete";
                    properties.Add("    [SugarColumn(ColumnName = \"is_deleted\")] public bool IsDeleted { get; set; }");
                }
                properties.Add(Has(cfg, "version")
                    ? "    [SugarColumn(ColumnName = \"version\")] public int Version { get; set; }"
                    : "    [SugarColumn(IsIgnore = true)] public int Version { get; set; }");
            }
            foreach (var c in cfg.Columns.Where(c => !Reserved(c.ColumnName) ||
                !auditable && c.ColumnName is not ("id" or "version" or "tenant_id" or "is_deleted")))
            {
                var index = Array.FindIndex(lines, line => line.Contains("ColumnName = \"" + c.ColumnName + "\""));
                properties.Add(lines[index]);
                properties.Add(lines[index + 1]);
                if (!Reserved(c.ColumnName) && !lines[index].Contains("JsonIgnore") && Present(c.InForm) && (cfg == input || c.ColumnName != input.SubTableFkName))
                    assignments.Add($"{to}.@{c.PropertyName} = {from}.@{c.PropertyName};");
            }
            var body = $$"""
                using System;
                using LuXiu.Core;
                using SqlSugar;
                namespace {{ns}};
                [SugarTable("{{cfg.TableName}}")]
                public sealed class @{{cfg.EntityName}} : {{basis}}
                {
                {{string.Join("\n", properties)}}
                }
                """;
            return (file with { Content = body }, string.Join("\n        ", assignments));
        }

        if (!Has(input, "id") || child != null && !Has(child, "id"))
        {
            if (input.TemplateCategory == "CRUD") return new(files.ToArray());
            throw new Fault(ErrorCodes.CodegenFieldInvalid);
        }
        string Storage(CodegenInput cfg)
        {
            var type = "@" + cfg.EntityName;
            if (HasBase(cfg)) return $$"""
                public void Write({{type}} row, int version)
                {
                    if (row.Id == 0) Store.Add(row); else Store.Save(row, version);
                }
                public void Remove({{type}} row) => Store.Remove(row);
                """;
            var guard = (tenant ? " && x.TenantId == tenantId" : "") +
                (Has(cfg, "version") ? " && x.Version == version" : "") +
                (Has(cfg, "is_deleted") ? " && !x.IsDeleted" : "");
            var remove = Has(cfg, "is_deleted")
                ? "row.IsDeleted = true; Write(row, row.Version);"
                : $$"""
                    var version = row.Version;
                    var tenantId = Store.TenantId;
                    if (Store.Db.Deleteable<{{type}}>().Where(x => x.Id == row.Id{{guard}}).ExecuteCommand() != 1)
                        throw Fault.Conflict();
                    """;
            return $$"""
                public void Write({{type}} row, int version)
                {
                    {{(tenant ? "var tenantId = Store.TenantId; row.TenantId = tenantId;" : "")}}
                    if (row.Id == 0)
                    {
                        row.Id = Yitter.IdGenerator.YitIdHelper.NextId();
                        Store.Db.Insertable(row).ExecuteCommand();
                        return;
                    }
                    {{(Has(cfg, "version") ? "row.Version = version + 1;" : "")}}
                    if (Store.Db.Updateable(row).Where(x => x.Id == row.Id{{guard}}).ExecuteCommand() != 1)
                        throw Fault.Conflict();
                }
                public void Remove({{type}} row)
                {
                    {{remove}}
                }
                """;
        }
        var (model, assign) = Model(input, "row", "input");
        files[0] = model;
        var detail = "";
        var replace = "";
        var cascade = "";
        if (child != null)
        {
            var (childModel, map) = Model(child, "item", "source");
            files.Add(childModel);
            detail = $$"""
                private List<@{{childName}}> Details(long id) => store.Rows<@{{childName}}>().Where(d => d.@{{fk}} == id).ToList();
                """;
            cascade = "foreach (var item in Details(id)) repository.Remove(item);";
            replace = $$"""
                if (command.Details == null) throw Fault.Conflict();
                var id = row.Id;
                var prior = Details(id).ToDictionary(x => x.Id);
                foreach (var source in command.Details)
                {
                    if (source.Id != 0 && !prior.ContainsKey(source.Id)) throw Fault.Conflict();
                    var item = source.Id == 0 ? new @{{childName}}() : prior[source.Id];
                    prior.Remove(source.Id);
                    {{map}}
                    item.@{{fk}} = id;
                    repository.Write(item, source.Version);
                }
                foreach (var stale in prior.Values) repository.Remove(stale);
                """;
        }

        var treeMembers = "";
        var verify = "";
        var protect = "";
        if (tree)
        {
            var key = Prop(input, input.TreeCodeColumn);
            var parent = Prop(input, input.TreeParentCodeColumn);
            var label = Prop(input, input.TreeNameColumn);
            treeMembers = $$"""
                public sealed record Node(@{{entity}} Value, string Label, List<Node> Children);
                private static string Code(@{{entity}} row) => Convert.ToString(row.@{{key}}) ?? "";
                private static string Parent(@{{entity}} row) => Convert.ToString(row.@{{parent}}) ?? "";
                private static Dictionary<string, @{{entity}}> ValidateTree(IEnumerable<@{{entity}}> values)
                {
                    var index = new Dictionary<string, @{{entity}}>();
                    foreach (var row in values)
                        if (Code(row) is "" or "0" || !index.TryAdd(Code(row), row)) throw Fault.Conflict();
                    foreach (var row in index.Values)
                    {
                        var visited = new HashSet<string> { Code(row) };
                        var next = Parent(row);
                        while (next is not ("" or "0"))
                        {
                            if (!visited.Add(next) || !index.TryGetValue(next, out var ancestor)) throw Fault.Conflict();
                            next = Parent(ancestor);
                        }
                    }
                    return index;
                }
                public List<Node> Tree()
                {
                    var rows = ValidateTree(store.Rows<@{{entity}}>().ToList());
                    var children = rows.Values.ToLookup(r => Parent(r) == "0" ? "" : Parent(r));
                    List<Node> Build(string id) => children[id].Select(r => new Node(r, Convert.ToString(r.@{{label}}) ?? "", Build(Code(r)))).ToList();
                    return Build("");
                }
                """;
            verify = "ValidateTree(store.Rows<@" + entity + ">().ToList());";
            protect = "if (store.Rows<@" + entity + ">().ToList().Any(r => Parent(r) == Code(row))) throw Fault.Conflict();";
        }

        files[1] = files[1] with { Content = $$"""
            using System;
            using System.Linq;
            using System.Collections.Generic;
            using LuXiu.Core;
            namespace {{ns}};
            public sealed record {{entity}}Command(@{{entity}} Value{{(child == null ? "" : ", List<@" + childName + "> Details")}});
            public sealed class {{entity}}Service({{entity}}Repository repository)
            {
                private Store store => repository.Store;
                public Page<@{{entity}}> List(Query q) => q.Read(repository.Rows());
                {{treeMembers}}
                {{detail}}
                private @{{entity}} Find(long id) => repository.Rows().First(row => row.Id == id) ?? throw Fault.Missing();
                public {{entity}}Command Detail(long id) => new(Find(id){{(child == null ? "" : ", Details(id)")}});
                public {{entity}}Command Save({{entity}}Command command) => store.Atomic(() =>
                {
                    var input = command.Value;
                    var row = input.Id == 0 ? new @{{entity}}() : Find(input.Id);
                    {{assign}}
                    repository.Write(row, input.Version);
                    {{verify}}
                    {{replace}}
                    return Detail(row.Id);
                });
                public bool Delete(long id) => store.Atomic(() =>
                {
                    var row = Find(id);
                    {{protect}}
                    {{cascade}}
                    repository.Remove(row);
                    return true;
                });
            }
            """ };
        var treeAction = tree ? $$"""
                [HttpGet("tree"), RequirePermission("{{module}}.view")]
                public IActionResult Tree() => Ok(Send(service.Tree()));
            """ : "";
        files[2] = files[2] with { Content = files[2].Content.TrimEnd().TrimEnd('}') + "\n" + $$"""
            {{treeAction}}
                [HttpGet("{id:long}"), RequirePermission("{{module}}.view")]
                public IActionResult Detail(long id) => Ok(Send(service.Detail(id)));
                [HttpPost, RequirePermission("{{module}}.manage")]
                public Result<{{entity}}Command> Save({{entity}}Command input) => Send(service.Save(input));
                [HttpDelete("{id:long}"), RequirePermission("{{module}}.manage")]
                public Result<bool> Delete(long id) => Send(service.Delete(id));
            }
            """ };

        var page = files[3].Content;
        if (tree)
        {
            var parent = JsonProp(input.TreeParentCodeColumn);
            page = page.Replace(":data=\"rows\"", ":data=\"rows\" row-key=\"value." + JsonProp(input.TreeCodeColumn) + "\"")
                .Replace(":prop=\"f.prop\"", ":prop=\"'value.' + f.prop\"")
                .Replace("<component :is=", $"<el-tree-select v-if=\"f.prop === '{parent}'\" v-model=\"draft[f.prop]\" :data=\"rows\" :props=\"{{ label: 'label', value: (node: any) => node.value.{JsonProp(input.TreeCodeColumn)} }}\" check-strictly />\n      <component v-else :is=");
        }
        if (child != null)
        {
            var fields = child.Columns.Where(c => Present(c.InForm) && !Reserved(c.ColumnName) && c.ColumnName != input.SubTableFkName &&
                !files.Last().Content.Split('\n').Any(s => s.Contains("JsonIgnore") && s.Contains("\"" + c.ColumnName + "\"")))
                .Select(c => JsonNamingPolicy.CamelCase.ConvertName(c.PropertyName));
            page = page.Replace("</script>", "const columns = " + JsonSerializer.Serialize(fields) + " as string[]\n" + """
                const details = reactive<Record<string, string>[]>([])
                </script>
                """).Replace("</el-form>", """
                  <el-button @click="details.push({})">+</el-button>
                  <el-table :data="details">
                    <el-table-column v-for="key in columns" :key="key" :label="key">
                      <template #default="{ row }"><el-input v-model="row[key]" /></template>
                    </el-table-column>
                    <el-table-column><template #default="{ $index }"><el-button @click="details.splice($index,1)">−</el-button></template></el-table-column>
                  </el-table>
                </el-form>
                """);
        }
        page = page.Replace("</script>", "const emit = defineEmits<{ save: [command: object] }>()\n</script>")
            .Replace("</el-form>", "<el-button @click=\"emit('save',{ value: draft" + (child == null ? "" : ", details") + " })\">Save</el-button>\n  </el-form>");
        page = page.Replace("defineProps<{ rows: Record<string, unknown>[] }>()",
            "const props = defineProps<{ rows: Record<string, unknown>[]; command?: { value: Record<string, string>; details?: Record<string, string>[] } }>()")
            .Replace("import { reactive }", "import { reactive, watch }")
            .Replace("</script>", $$"""
                watch(() => props.command, command => {
                  for (const key of Object.keys(draft)) delete draft[key]
                  Object.assign(draft, command?.value ?? {})
                  {{(child == null ? "" : "details.splice(0, details.length, ...(command?.details ?? []).map(row => ({ ...row })))")}}
                }, { immediate: true })
                </script>
                """);
        files[3] = files[3] with { Content = page };
        var path = $"server/{module}/{entity}";
        files.Add(new(path + "Repository.cs", "csharp", $$"""
            using LuXiu.Core;
            using SqlSugar;
            namespace {{ns}};
            public sealed class {{entity}}Repository(Access access)
            {
                public Store Store => {{(tenant ? "access.Current" : "access.Platform ? access.Current : throw Fault.Denied()")}};
                public ISugarQueryable<@{{entity}}> Rows() => Store.Rows<@{{entity}}>();
                {{Storage(input)}}
                {{(child == null ? "" : Storage(child))}}
            }
            """));
        files.Add(new(path + "Module.cs", "csharp", $$"""
            using Microsoft.Extensions.DependencyInjection;
            namespace {{ns}};
            public static class {{entity}}Module
            {
                public static IServiceCollection Add{{entity}}(this IServiceCollection services) =>
                    services.AddScoped<{{entity}}Repository>().AddScoped<{{entity}}Service>();
            }
            """));
        var route = "/" + module + "/" + entity;
        files.Add(new(path + ".menu.json", "json", JsonSerializer.Serialize(new
        {
            code = module + "." + entity, routePath = route, title = entity, menuType = "ROUTE",
            scope = "COMMON", permissionCode = module + ".view",
            buttons = new[] { new { code = module + "." + entity + ".manage", permissionCode = module + ".manage" } }
        }, JsonSerializerOptions.Web)));
        return new(files.ToArray());
    }
}

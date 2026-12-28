using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;

namespace LuXiu.Core;

/// <summary>业务代码预览。</summary>
public sealed partial class DevelopmentTools(Database db, ISchemaPlan plan, IConfiguration config, IHostEnvironment environment, PlatformSettings settings)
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
        var models = plan.ExpectedTables(true).Select(t => database.EntityMaintenance.GetEntityInfo(t))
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

    /// <summary>按列配置生成后端与前端代码预览。</summary>
    private CodePreview BasePreview(CodegenInput input)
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
        var properties = new List<string>();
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
            var attr = hidden ? "System.Text.Json.Serialization.JsonIgnore, " : "";
            properties.Add($"    [{attr}SugarColumn(ColumnName = \"{col.ColumnName}\", IsPrimaryKey = {meta.IsPrimaryKey.ToString().ToLowerInvariant()})]\n" +
                $"    public {PropertyType(meta)} @{col.PropertyName} {{ get; set; }} = default!;");
        }
        var ns = "LuXiu.Generated.@" + module.Replace('-', '_');
        var path = $"server/{module}/{entity}";
        var model = $$"""
            using System;
            using SqlSugar;
            namespace {{ns}};
            [SugarTable("{{table.TableName}}")]
            public sealed class @{{entity}}
            {
            {{string.Join("\n", properties)}}
            }
            """;
        var tenant = table.Columns.Any(c => c.ColumnName == "tenant_id");
        var predicates = (tenant ? ".Where(\"tenant_id = @tenant\", new { tenant = store.TenantId })" : "") +
            (table.Columns.Any(c => c.ColumnName == "is_deleted") ? ".Where(\"is_deleted = 0\")" : "");
        var service = $$"""
            using LuXiu.Core;
            namespace {{ns}};
            public sealed class {{entity}}Service(Access access)
            {
                public Page<@{{entity}}> List(Query query)
                {
                    var store = {{(tenant ? "access.Current" : "access.Platform ? access.Current : throw Fault.Denied()")}};
                    return query.Read(store.Rows<@{{entity}}>(){{predicates}}, "{{input.Columns[0].PropertyName}}");
                }
            }
            """;
        var controller = $$"""
            using LuXiu.Core;
            using Microsoft.AspNetCore.Mvc;
            namespace {{ns}};
            [Route("api/v1/{{module}}/{{entity}}")]
            public sealed class {{entity}}Controller({{entity}}Service service) : Api
            {
                [HttpGet, RequirePermission("{{module}}.view")]
                public Result<Page<@{{entity}}>> List([FromQuery] Query query) => Send(service.List(query));
            }
            """;
        var config = input.Columns.Where(c => !hiddenColumns.Contains(c.ColumnName))
            .Select(c => new { prop = JsonNamingPolicy.CamelCase.ConvertName(c.PropertyName),
                c.ControlType, c.QueryType, c.InList, inForm = Present(c.InForm) && c.ColumnName != "tenant_id" &&
                    !table.Columns.Any(m => m.ColumnName == c.ColumnName && m.IsPrimaryKey) });
        var vue = $$"""
            <script setup lang="ts">
            import { reactive } from 'vue'
            defineProps<{ rows: Record<string, unknown>[] }>()
            const controls: Record<string, string> = {
              Input: 'el-input', InputNumber: 'el-input-number', DictSelector: 'el-select', TreeSelector: 'el-tree-select',
              DatePicker: 'el-date-picker', TextArea: 'el-input', Switch: 'el-switch', Upload: 'el-upload', Editor: 'el-input'
            }
            const fields: { prop: string; controlType: string; queryType: string; inList: boolean; inForm: boolean }[] = {{JsonSerializer.Serialize(config, JsonSerializerOptions.Web)}}
            const draft = reactive<Record<string, string>>({})
            </script>
            <template>
              <el-table :data="rows">
                <el-table-column v-for="f in fields.filter(x => x.inList)" :key="f.prop" :prop="f.prop" :label="f.prop" />
              </el-table>
              <el-form :model="draft">
                <el-form-item v-for="f in fields.filter(x => x.inForm)" :key="f.prop" :label="f.prop">
                  <component :is="controls[f.controlType]" v-model="draft[f.prop]"
                    :type="['TextArea', 'Editor'].includes(f.controlType) ? 'textarea' : undefined" />
                </el-form-item>
              </el-form>
            </template>
            """;
        return new([new(path + ".cs", "csharp", model), new(path + "Service.cs", "csharp", service),
            new(path + "Controller.cs", "csharp", controller), new($"web/src/modules/{module}/{entity}Page.vue", "vue", vue)]);
    }
}

using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;

namespace LuXiu.Core;

/// <summary>业务代码预览。</summary>
public sealed partial class DevelopmentTools(Database db, ISchemaPlan plan, IConfiguration config, IHostEnvironment environment, RuntimeSettings settings)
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
}

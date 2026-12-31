using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

/// <summary>数据库列结构。</summary>
/// <param name="ColumnName">物理列名。</param>
/// <param name="DataType">数据库列类型。</param>
/// <param name="IsNullable">数据库列是否允许空值。</param>
/// <param name="IsPrimaryKey">是否为主键。</param>
/// <param name="ColumnComment">列说明。</param>
public record ColumnMetadata(string ColumnName, string DataType, bool IsNullable, bool IsPrimaryKey, string ColumnComment);

/// <summary>业务表及其列定义。</summary>
/// <param name="TableName">物理表名。</param>
/// <param name="TableComment">表说明。</param>
/// <param name="Columns">列定义列表。</param>
public record TableMetadata(string TableName, string TableComment, List<ColumnMetadata> Columns);

/// <summary>生成文件的相对路径与预览内容。</summary>
/// <param name="Path">路径。</param>
/// <param name="Language">文件语言。</param>
/// <param name="Content">生成的文件正文。</param>
public record CodeFile(string Path, string Language, string Content);

/// <summary>生成的多文件代码预览。</summary>
/// <param name="Files">生成的文件列表。</param>
public record CodePreview(CodeFile[] Files);

/// <summary>生成代码中的列映射和控件选项。</summary>
/// <param name="ColumnName">物理列名。</param>
/// <param name="PropertyName">生成的属性名称。</param>
/// <param name="ControlType">表单控件类型。</param>
/// <param name="QueryType">生成的查询条件类型。</param>
/// <param name="InList">是否在列表展示。</param>
/// <param name="InForm">是否生成表单控件。</param>
public record ColumnInput(string ColumnName, string PropertyName, string ControlType, string QueryType,
    [Required] bool? InList = null, [Required] bool? InForm = null);

/// <summary>代码预览的目标表、模块与列设置。</summary>
/// <param name="TableName">物理表名。</param>
/// <param name="EntityName">实体名称。</param>
/// <param name="ModuleName">目标模块名称。</param>
/// <param name="Columns">列定义列表。</param>
/// <param name="TemplateCategory">模板 CRUD、TREE 或 SUB。</param>
/// <param name="TreeCodeColumn">节点标识列。</param>
/// <param name="TreeParentCodeColumn">父节点列。</param>
/// <param name="TreeNameColumn">树展示列。</param>
/// <param name="SubTableName">明细表。</param>
/// <param name="SubTableFkName">关联主键的明细外键列。</param>
/// <param name="Version">配置版本。</param>
public record CodegenInput(string TableName, string EntityName, string ModuleName, ColumnInput[] Columns,
    [Required] string? TemplateCategory = null, string? TreeCodeColumn = null, string? TreeParentCodeColumn = null,
    string? TreeNameColumn = null, string? SubTableName = null, string? SubTableFkName = null, int? Version = null);

/// <summary>导入单张主库物理表。</summary>
public record TableImport(string TableName, [Required] string? ModuleName, [Required] string? TemplateCategory);

/// <summary>物理列与当前配置。</summary>
public record GeneratorDetail(GeneratorTable Table, TableMetadata Metadata);

/// <summary>当前宿主是否允许生成。</summary>
public record GeneratorStatus(bool Enabled);

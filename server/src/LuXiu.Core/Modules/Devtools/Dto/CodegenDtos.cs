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

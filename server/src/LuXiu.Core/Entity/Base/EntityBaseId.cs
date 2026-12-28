namespace LuXiu.Core;

/// <summary>具有长整型主键的实体基类。</summary>
public abstract class EntityBaseId
{
    /// <summary>唯一标识，接口以十进制字符串传输。</summary>
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true)]
    public long Id { get; set; }
}

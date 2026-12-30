namespace LuXiu.Core;

/// <summary>由组合层提供当前产品的全量模型清单。</summary>
public interface ISchemaPlan
{
    /// <summary>返回当前版本应存在的实体。</summary>
    IEnumerable<Type> ExpectedTables(bool main);
}

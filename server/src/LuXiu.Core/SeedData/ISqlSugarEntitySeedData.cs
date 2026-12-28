namespace LuXiu.Core;

/// <summary>实体种子数据来源。</summary>
public interface ISqlSugarEntitySeedData<out T>
{
    /// <summary>返回初始化数据。</summary>
    IEnumerable<T> HasData();
}

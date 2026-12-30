namespace LuXiu.Core;

/// <summary>声明单表全局种子。与多表种子共用反射注册、排序和主库事务，仅补齐缺失的确定性主键。</summary>
public interface ISqlSugarEntitySeedData<out T> : IModuleSeed where T : EntityBase, new()
{
    /// <summary>返回带稳定标识的初始化记录，不以启动时间或枚举顺序生成主键。</summary>
    IEnumerable<T> HasData();

    void IModuleSeed.Apply(Store main)
    {
        if (main.Owner != Store.System) throw Fault.Denied();
        var rows = HasData().ToDictionary(row => row.Id);
        if (rows.Count == 0) return;
        if (rows.ContainsKey(0)) throw new InvalidOperationException($"Missing seed ID for {typeof(T).Name}.");
        var ids = rows.Keys.ToArray();
        foreach (var id in main.Rows<T>().Where(r => ids.Contains(r.Id)).Select(r => r.Id).ToList())
            rows.Remove(id);
        main.AddRange(rows.Values);
    }
}

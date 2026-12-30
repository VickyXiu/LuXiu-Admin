using System.Linq.Expressions;

namespace LuXiu.Core;

/// <summary>可由租户覆盖的全局配置。对外始终使用全局记录的稳定标识。</summary>
public abstract class BaselineEntry : EntityBaseTenant
{
    /// <summary>租户与全局记录配对的业务键。</summary>
    public abstract object SettingKey();

    /// <summary>仅共享对企业开放的内置配置。</summary>
    public virtual bool Shared() => true;

    /// <summary>仅在企业继承全局查询结果时移除宿主私有字段，不修改业务键和归属。</summary>
    public virtual void ClearHostOnlyFields() { }

    internal long? OverrideId { get; set; }

    /// <summary>当前记录是否来自租户对全局配置的覆盖。</summary>
    [SugarColumn(IsIgnore = true)]
    public bool IsOverridden => OverrideId.HasValue;

    /// <summary>当前记录是否可以恢复全局值。</summary>
    [SugarColumn(IsIgnore = true)]
    public bool CanReset => IsOverridden;
}

// 同组显式的企业默认项仅在读取时取代全局选项，恢复时无需同时删除其他行。
internal interface IDefaultOption
{
    long DefaultGroup { get; }
    bool IsDefault { get; set; }
}

/// <summary>全局基线与租户覆盖的查询、写入及恢复。</summary>
public sealed partial class Store
{
    /// <summary>仅按不变业务键预筛选，状态、标签、排序及分页必须在合并后应用。</summary>
    public List<T> Effective<T>(Expression<Func<T, bool>>? key = null) where T : BaselineEntry, new()
    {
        List<T> Read(Store store) => key == null ? store.Rows<T>().ToList() : store.Rows<T>().Where(key).ToList();
        var rows = Read(Global);
        if (TenantId == System) return rows;
        var result = new Dictionary<object, T>();
        foreach (var row in rows)
        {
            if (!row.Shared()) continue;
            row.ClearHostOnlyFields();
            result.Add(row.SettingKey(), row);
        }
        HashSet<long>? defaults = null;
        foreach (var row in Read(this))
        {
            if (row is IDefaultOption { IsDefault: true } selected)
                (defaults ??= []).Add(selected.DefaultGroup);
            var identity = row.SettingKey();
            if (result.TryGetValue(identity, out var global))
            {
                row.OverrideId = row.Id;
                row.Id = global.Id;
            }
            result[identity] = row;
        }
        if (defaults != null)
            foreach (var row in rows.OfType<IDefaultOption>())
                if (defaults.Contains(row.DefaultGroup)) row.IsDefault = false;
        return result.Values.ToList();
    }

    /// <summary>按对外标识读取生效配置。</summary>
    public T Setting<T>(long id) where T : BaselineEntry, new() =>
        Effective<T>().SingleOrDefault(x => x.Id == id) ?? throw Fault.Missing();

    /// <summary>新增本域配置，或在首次写入基线时创建租户覆盖行。</summary>
    public T SaveSetting<T>(T row, int? expected) where T : BaselineEntry, new()
    {
        if (row.Id == 0) return Add(row);
        if (expected.HasValue && row.Version != expected) throw Fault.Conflict();
        if (row.TenantId == Owner && !row.IsOverridden) return Save(row, expected);
        if (Owner == System || row.TenantId != System && row.TenantId != Owner) throw Fault.Denied();
        var id = row.Id;
        if (row.OverrideId is long localId)
        {
            row.Id = localId;
            try { return Save(row, expected); }
            finally { row.Id = id; }
        }
        if (!row.Shared()) throw Fault.Denied();
        row.Id = 0;
        row.Version++;
        try
        {
            Add(row);
            row.OverrideId = row.Id;
            return row;
        }
        finally { row.Id = id; }
    }

    /// <summary>仅物理删除本域覆盖行，允许再次覆盖同一业务键，不会删除全局或私有配置。</summary>
    public void Reset<T>(T row, int? expected = null) where T : BaselineEntry, new()
    {
        if (Owner == System || row.TenantId != Owner || row.OverrideId is not long localId) throw Fault.Denied();
        var version = expected ?? row.Version;
        var owner = Owner;
        if (Db.Deleteable<T>().Where(x => x.Id == localId && x.TenantId == owner && x.Version == version).ExecuteCommand() != 1)
            throw Fault.Conflict();
        if (Changes != null) Changes.Capture(row, Global.Get<T>(row.Id));
        Invalidate();
        NotifySchedule(row);
    }
}

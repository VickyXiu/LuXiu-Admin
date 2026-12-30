namespace LuXiu.Core;

/// <summary>内置字典种子。</summary>
[SeedOrder(80)]
public sealed class DictionarySeed : IModuleSeed
{
    void IModuleSeed.Apply(Store main) => Apply(main);

    /// <summary>按当前数据域补齐内置字典，补种事务提交后刷新该域的缓存版本。</summary>
    public static void Apply(Store db) => db.Atomic(() =>
    {
        var groups = db.Rows<DictType>().ToList().ToDictionary(t => t.Code);
        var items = db.Rows<DictItem>().Select(x => new { x.DictTypeId, x.Value }).ToList()
            .Select(x => (x.DictTypeId, x.Value)).ToHashSet();
        var missing = new List<DictItem>();
        var addedType = false;
        int index = 0;
        foreach (var seed in new Dictionaries().HasData())
        {
            index++;
            // 已有可维护字典保留租户的增删改，仅为系统枚举补缺项。
            if (groups.TryGetValue(seed.Code, out var type))
            {
                if (type.SysFlag != "Y" || !type.IsEnum) continue;
            }
            else
            {
                type = db.Add(new DictType { Id = SeedId.For<DictType>(seed.Code), Status = (int)CommonStatusEnum.Enabled, Name = seed.Name, Code = seed.Code, IsTenant = seed.IsTenant, SysFlag = "Y", OrderNo = index });
                addedType = true;
            }
            foreach (var (i, item) in seed.Options.Index())
                if (items.Add((type.Id, item.Value)))
                    missing.Add(new DictItem { Id = SeedId.For<DictItem>($"{seed.Code}:{item.Value}"), Status = (int)CommonStatusEnum.Enabled, DictTypeId = type.Id, Value = item.Value, Label = item.Label,
                        TagType = item.Tag, Code = item.Value, OrderNo = i + 1,
                        IsDefault = (seed.Code, item.Value) is ("codegen_control_type", "Input") or ("codegen_query_type", "EQ") });
        }
        if (!addedType && missing.Count == 0) return false;
        db.AddRange(missing);
        return true;
    });
}

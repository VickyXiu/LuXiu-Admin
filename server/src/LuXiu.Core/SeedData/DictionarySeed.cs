namespace LuXiu.Core;

/// <summary>内置字典种子。</summary>
public static class DictionarySeed
{
    /// <summary>补齐缺失的内置字典。</summary>
    public static void Apply(Store db, string? onlyCode = null)
    {
        if (onlyCode != null && db.Rows<DictType>().Any(t => t.Code == onlyCode)) return;
        var groups = db.Rows<DictType>().ToList().ToDictionary(t => t.Code);
        var items = db.Rows<DictItem>().ToList().Select(x => (x.DictTypeId, x.Value)).ToHashSet();
        int index = 0;
        foreach (var seed in new Dictionaries().HasData())
        {
            index++;
            if (onlyCode != null && onlyCode != seed.Code) continue;
            // Operator edits and removals of non-enum options survive a restart.
            if (groups.TryGetValue(seed.Code, out var type))
            {
                if (!type.IsEnum) continue;
            }
            else
                type = db.Add(new DictType { Status = (int)CommonStatusEnum.Enabled, Name = seed.Name, Code = seed.Code, IsTenant = seed.IsTenant, SysFlag = "Y", OrderNo = index });
            foreach (var (i, item) in seed.Options.Index())
                if (!items.Contains((type.Id, item.Value)))
                    db.Add(new DictItem { Status = (int)CommonStatusEnum.Enabled, DictTypeId = type.Id, Value = item.Value, Label = item.Label,
                        TagType = item.Tag, Code = item.Value, OrderNo = i + 1,
                        IsDefault = (seed.Code, item.Value) is ("codegen_control_type", "Input") or ("codegen_query_type", "EQ") });
        }
    }
}

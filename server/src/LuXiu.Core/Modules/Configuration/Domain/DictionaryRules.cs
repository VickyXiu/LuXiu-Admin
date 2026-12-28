namespace LuXiu.Core;

/// <summary>两级字典归属及系统保护规则。</summary>
public static class DictionaryRules
{
    /// <summary>保护系统类型编码、启用状态和可用范围。</summary>
    public static void CheckType(DictType type, TypeInput input)
    {
        var willProtect = type.SysFlag == "Y" || type.TenantId == Store.Platform && input.SysFlag == "Y";
        if (willProtect && input.Status != 1) throw new Fault(ErrorCodes.DictTypeProtected);
        if (type.IsEnum) throw new Fault(ErrorCodes.DictEnumReadOnly);
        if (type.SysFlag == "Y" && (input.Code != type.Code || input.IsTenant != type.IsTenant))
            throw new Fault(ErrorCodes.DictTypeProtected);
    }

    /// <summary>校验字典项归属与写权限。</summary>
    public static void Writable(DictType type, string? owner, bool platform, bool manage)
    {
        if (!platform && owner == "SYSTEM") throw new Fault(ErrorCodes.DictSystemForbidden);
        if (owner != (platform ? "SYSTEM" : "TENANT")) throw new Fault(ErrorCodes.DictOwnerInvalid);
        if (type.IsEnum) throw new Fault(ErrorCodes.DictEnumReadOnly);
        if (!platform && !manage) throw new Fault(ErrorCodes.DictTenantForbidden);
    }

}

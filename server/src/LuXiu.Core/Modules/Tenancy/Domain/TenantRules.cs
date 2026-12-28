namespace LuXiu.Core;

/// <summary>平台保护和独立数据库隔离规则。</summary>
public static class TenantRules
{
    /// <summary>平台租户禁止停用、删除或续期。</summary>
    public static void Protect(long id)
    {
        if (id == Store.Platform) throw new Fault(ErrorCodes.PlatformTenantProtected);
    }

    /// <summary>开户后不允许切换隔离模式。</summary>
    public static void Check(Tenant t, TenantInput input)
    {
        if (t.IsPlatform && (input.Status != 1 || input.ExpireTime != null || input.TenantType != 1 || input.Code != t.Code))
            throw new Fault(ErrorCodes.PlatformTenantProtected);
        if (input.TenantType is not (1 or 2)) throw new Fault(ErrorCodes.TenantTypeInvalid);
        if (t.Id != 0 && input.TenantType != t.TenantType)
            throw new Fault(ErrorCodes.TenantIsolationChangeNotAllowed);
    }

    /// <summary>独立库必须提供连接，SQLite 只接受由租户配置标识推导的文件名。</summary>
    public static void ValidateConnection(Tenant t, string value)
    {
        // Never pass arbitrary SQLite paths or connection options from an HTTP body.
        if (t.DbType == 2)
        {
            if (value != "" && value != t.ConfigId && value != t.ConfigId + ".db" &&
                !value.Equals($"Data Source={t.ConfigId}.db", StringComparison.OrdinalIgnoreCase))
                throw new Fault(ErrorCodes.TenantSqlitePathInvalid);
            return;
        }
        if (string.IsNullOrWhiteSpace(value)) throw new Fault(ErrorCodes.TenantConnectionRequired);
    }

    /// <summary>校验从库配置并判断是否需要替换。</summary>
    public static bool HasReplicas(string raw)
    {
        try
        {
            var slaves = JsonSerializer.Deserialize<string[]>(raw);
            if (slaves == null || slaves.Any(string.IsNullOrWhiteSpace)) throw new Fault(ErrorCodes.TenantSlaveConnectionsInvalid);
            return slaves.Length > 0;
        }
        catch (JsonException) { throw new Fault(ErrorCodes.TenantSlaveConnectionsInvalid); }
    }
}

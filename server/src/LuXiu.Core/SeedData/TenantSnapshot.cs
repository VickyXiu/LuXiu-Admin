namespace LuXiu.Core;

/// <summary>开户事务内按租户分配新标识。共享库沿用主事务，独立库使用独立事务。</summary>
public sealed class TenantSnapshot(Store source, Store writer, long tenantId)
{
    private readonly Dictionary<long, long> ids = new() { [0] = 0 };
    private static long Next() => Yitter.IdGenerator.YitIdHelper.NextId();

    /// <summary>复制指定实体，将原标识留在本次开户的映射表中。</summary>
    public void Copy<T>(Action<T>? prepare = null, Func<T, bool>? include = null) where T : EntityBaseTenant, new()
    {
        var rows = source.Rows<T>().ToList().Where(r => include == null || include(r)).ToList();
        foreach (var row in rows) ids[row.Id] = Next();
        foreach (var row in rows)
        {
            row.Id = ids[row.Id];
            prepare?.Invoke(row);
        }
        Insert(rows);
    }

    private void Insert<T>(List<T> rows) where T : EntityBaseTenant, new()
    {
        foreach (var row in rows)
        {
            row.TenantId = tenantId;
            row.Version = 0;
            row.CreatedAt = row.UpdatedAt = DateTime.UtcNow;
            writer.Actor.StampCreation(row);
        }
        foreach (var part in rows.Chunk(100)) writer.Db.Insertable(part).ExecuteCommand();
    }

    internal void Create(Organization root, User admin, IEnumerable<IModuleSeed> modules)
    {
        Insert([root]);
        Insert([admin]);
        SyncMenus(null, source.Rows<TenantFeatureGrant>().First(g => g.TenantId == tenantId));
        Copy<DictType>();
        Copy<DictItem>(x => x.DictTypeId = ids[x.DictTypeId]);
        Copy<Parameter>(x =>
        {
            if (x.IsSecret || x.Code is "mail.capture_folder" or "web.public_origin" or "notification.allowed_webhook_origins")
                x.DefaultValue = "";
            if (x.Code == "mail.mode") x.DefaultValue = "CAPTURE";
            if (x.Code == "captcha.mode" && x.DefaultValue == "TURNSTILE") x.DefaultValue = ParameterSeed.InitialCaptchaMode;
        });
        Copy<Language>();
        Copy<InterfacePack>(x => x.LanguageId = ids[x.LanguageId]);
        Copy<LangText>(x => x.EntityId = ids[x.EntityId], x => ids.ContainsKey(x.EntityId));
        var storage = StorageSeed.Local(true);
        storage.Id = Next();
        Insert([storage]);
        Copy<OpenDefaults>();
        Copy<EndpointPolicy>(include: p => OpenCatalog.IsTenantEndpoint(p.Code));
        Copy<LogArchiveSetting>();
        Copy<ScheduledTask>(x =>
        {
            x.LastMessage = x.LastStatus = "";
            x.LastRunAt = null;
            x.LastDurationMs = 0;
        }, x => x.Code != ScheduledTaskSeed.Expiry && x.Code != ScheduledTaskSeed.Replay && x.Code != ScheduledTaskSeed.Presence);
        foreach (var module in modules) module.CopyTo(this);
    }

    internal void SyncMenus(Store? existing, TenantFeatureGrant? grant)
    {
        var available = Access.EnabledMenus(source, false);
        var rows = FeaturePolicy.Limit(available, grant);
        var current = existing?.Rows<Menu>().ToList().ToDictionary(x => x.Code, StringComparer.OrdinalIgnoreCase) ?? [];
        var allowed = rows.Select(x => x.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var item in current.Values.Where(x => x.BuiltIn && x.Revoked == allowed.Contains(x.Code)))
        {
            item.Revoked = !item.Revoked;
            if (writer == existing) existing.Save(item, item.Version);
            else
            {
                writer.Actor.StampUpdate(item);
                item.UpdatedAt = DateTime.UtcNow;
                var version = item.Version++;
                var changed = writer.Db.Updateable(item)
                    .UpdateColumns(m => new { m.Revoked, m.Version, m.UpdatedAt, m.UpdatedBy, m.UpdatedByType, m.UpdatedByName })
                    .Where(m => m.Id == item.Id && m.TenantId == tenantId && m.Version == version && !m.IsDeleted)
                    .ExecuteCommand();
                if (changed != 1) throw Fault.Conflict();
            }
        }
        List<Menu> added = [];
        foreach (var row in rows)
        {
            var old = row.Id;
            if (current.TryGetValue(row.Code, out var match))
            {
                if (match.BuiltIn) ids[old] = match.Id;
                continue;
            }
            if (!ids.TryGetValue(row.ParentId, out var parent)) continue;
            row.Id = ids[old] = Next();
            row.BuiltIn = true;
            row.ParentId = parent;
            added.Add(row);
        }
        Insert(added);
    }
}

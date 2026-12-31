namespace LuXiu.Application;

internal sealed class NoticeOrganizationLinkService(ParameterService parameters) : IOrganizationLink
{
    public void Move(Store store, long source, long target, long? userId)
    {
        var moveOwner = parameters.Policy(userId.HasValue ? "org.transfer_asset_owner" : "org.merge_asset_owner") == "MOVE";
        var moveAudience = !userId.HasValue && parameters.Policy("org.merge_notice_audience") == "MOVE";
        var rows = store.Rows<Notice>().Where(n => n.OrgId == source || n.AudienceType == "ORG");
        if (userId.HasValue) rows = rows.Where(n => n.CreatedBy == userId.Value);
        foreach (var row in rows.ToList())
        {
            var owner = moveOwner && row.OrgId == source;
            var audience = moveAudience && row.AudienceType == "ORG" && row.AudienceIds.Contains(source.ToString());
            if (!owner && !audience) continue;
            if (owner) row.OrgId = target;
            if (audience) row.AudienceIds = row.AudienceIds.Select(x => x == source.ToString() ? target.ToString() : x).Distinct().ToArray();
            store.Save(row, row.Version);
        }
    }
}

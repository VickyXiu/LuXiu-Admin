namespace LuXiu.Application;

public sealed partial class OaProcesses
{
    private ISugarQueryable<OaInstance> Ledger(long? definitionId, DateTime? from, DateTime? to)
    {
        access.Require("oa.monitor");
        if (from >= to) throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "to"));
        if (definitionId.HasValue) Db.Get<OaDefinition>(definitionId.Value);
        return Db.Rows<OaInstance>().WhereIF(definitionId.HasValue, i => i.DefinitionId == definitionId)
            .WhereIF(from.HasValue, i => i.CreatedAt >= from).WhereIF(to.HasValue, i => i.CreatedAt < to);
    }

    internal OaStatistics Statistics(long? definitionId, DateTime? from, DateTime? to)
    {
        int started = 0, approved = 0, rejected = 0, closed = 0;
        decimal ticks = 0;
        var ranks = new Dictionary<(long Def, string Key), OaTimeoutRank>();
        var query = Ledger(definitionId, from, to);
        long cursor = 0;
        while (true)
        {
            var rows = query.Clone().Where(i => i.Id > cursor).OrderBy(i => i.Id).Take(500)
                .Select(i => new { i.Id, i.DefinitionId, i.ProcessName, i.Status, i.CreatedAt, i.FinishedAt }).ToList();
            if (rows.Count == 0) break;
            foreach (var row in rows)
            {
                started++;
                if (row.Status == "APPROVED") approved++;
                if (row.Status == "REJECTED") rejected++;
                if (row.FinishedAt is DateTime end)
                {
                    ticks += Math.Max(0, (end - row.CreatedAt).Ticks);
                    closed++;
                }
            }
            var headers = rows.ToDictionary(i => i.Id);
            var ids = headers.Keys.ToArray();
            var due = Db.Rows<OaRecord>().Where(r => ids.Contains(r.InstanceId) && r.Action == "TIMEOUT")
                .Select(r => new { r.InstanceId, r.TaskId, r.NodeKey }).ToList();
            var names = due.Select(r => r.TaskId!.Value).Distinct().Chunk(500)
                .SelectMany(batch => Db.Rows<OaTask>().Where(t => batch.Contains(t.Id))
                    .Select(t => new { t.Id, t.NodeName }).ToList()).ToDictionary(t => t.Id, t => t.NodeName);
            foreach (var hit in due)
            {
                var row = headers[hit.InstanceId];
                var key = (row.DefinitionId, hit.NodeKey);
                var count = ranks.TryGetValue(key, out var rank) ? rank.Count : 0;
                ranks[key] = new(row.DefinitionId, row.ProcessName, hit.NodeKey, names[hit.TaskId!.Value], count + 1);
            }
            cursor = rows[^1].Id;
        }
        return new(started, approved, rejected, approved + rejected == 0 ? null : Math.Round(100m * approved / (approved + rejected), 2),
            closed == 0 ? null : Math.Round(ticks / TimeSpan.TicksPerHour / closed, 4),
            ranks.Values.OrderByDescending(r => r.Count).ThenBy(r => r.DefinitionId).ThenBy(r => r.NodeKey).ToArray());
    }

    internal FileContentResult Export(long definitionId, string? format, DateTime? from, DateTime? to, bool english)
    {
        var query = Ledger(definitionId, from, to);
        var rows = query.Clone().OrderBy(i => i.Id).Take(10001).Select(i => new { i.Id, i.ProcessVersionId }).ToList();
        if (rows.Count > 10000) throw new Fault(ErrorCodes.ExportLimit);
        var versions = rows.Select(i => i.ProcessVersionId).Distinct().ToList();
        if (versions.Count == 0)
        {
            var def = Db.Get<OaDefinition>(definitionId);
            if (def.PublishedVersion > 0)
            {
                var number = def.PublishedVersion;
                versions.Add(Db.Rows<OaVersion>().First(v => v.DefinitionId == definitionId && v.VersionNo == number).Id);
            }
        }
        var visible = new Dictionary<long, Dictionary<string, OaForm.Field>>();
        var columns = new Dictionary<string, string>();
        foreach (var batch in versions.Chunk(100))
        {
            foreach (var snapshot in Db.Rows<OaVersion>().Where(v => batch.Contains(v.Id)).OrderBy(v => v.VersionNo).ToList())
            {
                var permissions = OaForm.MonitorPermissions(OaFlow.Read<OaNodeInput[]>(snapshot.NodesJson));
                var fields = OaForm.Frozen(snapshot).Fields.Where(p => permissions.ContainsKey(p.Key)).ToDictionary();
                visible[snapshot.Id] = fields;
                foreach (var (key, field) in fields) columns[key] = field.Label;
            }
        }
        if (columns.Count > 1000) throw new Fault(ErrorCodes.ExportLimit);
        string[] headers = english
            ? ["Serial number", "Process", "Version", "Title", "Initiator", "Status", "Started at", "Finished at", .. columns.Values]
            : ["审批单号", "流程名称", "版本", "申请标题", "发起人", "状态", "发起时间", "办结时间", .. columns.Values];
        IEnumerable<object?[]> Values()
        {
            foreach (var batch in rows.Select(i => i.Id).Chunk(100))
            {
                var apps = query.Clone().Where(i => batch.Contains(i.Id)).OrderBy(i => i.Id).IgnoreColumns(i => i.StateJson)
                    .ToList().Select(i => (Row: i, Fields: visible[i.ProcessVersionId],
                        Data: OaFlow.Read<Dictionary<string, JsonElement>>(i.DataJson))).ToList();
                var users = OaOutput.Accounts(Db, apps.SelectMany(r => OaOutput.UserIds(r.Fields.Values, r.Data)));
                foreach (var (row, fields, data) in apps)
                    yield return [row.SerialNo, row.ProcessName, row.ProcessVersion, row.Title, row.InitiatorName,
                        OaOutput.Status(row.Status, english), row.CreatedAt, row.FinishedAt,
                        .. columns.Keys.Select(key => fields.TryGetValue(key, out var field)
                            ? OaOutput.Value(field, data.GetValueOrDefault(key), english, users) : null)];
            }
        }
        return Workbooks.Export(format, "approvals", headers, Values());
    }
}

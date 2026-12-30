using System.Diagnostics;

namespace LuXiu.Core;

public sealed partial class Operations
{
    private static readonly System.Collections.Concurrent.ConcurrentQueue<(long TenantId, SlowSample Sample)> Slow = new();
    internal static void Sample(long tenantId, string operation, double ms)
    {
        Slow.Enqueue((tenantId, new(operation, ms, DateTime.UtcNow, Activity.Current?.Id)));
        while (Slow.Count > 50) Slow.TryDequeue(out _);
    }

    internal Performance Metrics()
    {
        using var process = Process.GetCurrentProcess();
        var timer = Stopwatch.StartNew();
        var overview = Overview();
        timer.Stop();
        var drive = new DriveInfo(Path.GetPathRoot(AppContext.BaseDirectory)!);
        return new(overview, Environment.ProcessorCount, process.TotalProcessorTime.TotalSeconds, process.Threads.Count,
            drive.AvailableFreeSpace, ThreadPool.PendingWorkItemCount, timer.Elapsed.TotalMilliseconds, Slow.Reverse()
                .Where(x => x.TenantId == Main.Owner).Select(x => x.Sample).ToArray());
    }

    internal void Heartbeat()
    {
        var row = db.Main.Rows<InstancePulse>().First(n => n.NodeId == Node) ?? new InstancePulse { NodeId = Node };
        // 跨租户共享的实例心跳只保存主机指标，慢查询及跟踪号仅在所属租户的本节点可见。
        row.Metrics = JsonSerializer.Serialize(Metrics() with { SlowQueries = [] });
        row.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        if (row.Id > 0) db.Context.Db.Updateable(row).ExecuteCommand();
        else
        {
            row.Id = Yitter.IdGenerator.YitIdHelper.NextId();
            db.Context.Db.Insertable(row).ExecuteCommand();
        }
    }

    internal InstanceStatus[] Instances(bool english, string? id = null)
    {
        var list = db.Main.Rows<InstancePulse>().ToList();
        if (list.All(x => x.NodeId != Node))
            list.Add(new() { NodeId = Node, UpdatedAt = clock.GetUtcNow().UtcDateTime });
        var task = db.Main.Rows<ScheduledTask>().First(t => t.Code == ScheduledTaskSeed.Presence);
        var now = clock.GetUtcNow().UtcDateTime;
        var selected = list.Where(x => id == null || id == x.NodeId).ToList();
        var nodes = selected.Select(x => x.NodeId).ToArray();
        var history = Main.Rows<ScheduledTaskLog>().Where(l => nodes.Contains(l.NodeId))
            .Select(l => new { l.NodeId, l.TaskId }).Distinct().ToList().ToLookup(l => l.NodeId, l => l.TaskId);
        var names = TaskProgress.Read(Main).ToDictionary(t => t.Id,
            t => english ? BuiltInLabels.TaskName(t) : t.Name);
        return selected.Select(x =>
        {
            var until = x.UpdatedAt;
            for (var i = 0; i < 3; i++) until = TaskSchedule.Next(task.CronExpression, until, Zone);
            var ids = history[x.NodeId].ToArray();
            return new InstanceStatus(x.NodeId, x.UpdatedAt, x.NodeId == Node || until > now, ids,
                id == null ? null : x.NodeId == Node ? Metrics() : JsonSerializer.Deserialize<Performance>(x.Metrics))
            {
                Tasks = ids.Select(key => new InstanceTask(key, names.GetValueOrDefault(key) ?? "")).ToArray()
            };
        }).ToArray();
    }

    internal TableDiff[] Tables(string? keyword)
    {
        var db = Main.Db;
        var entities = schema.ExpectedTables(Equals(db.CurrentConnectionConfig.ConfigId, Store.MainConfigId)).Select(t => db.EntityMaintenance.GetEntityInfo(t))
            .ToDictionary(e => e.DbTableName, StringComparer.OrdinalIgnoreCase);
        var physical = db.DbMaintenance.GetTableInfoList(false).Select(t => t.Name)
            .Where(n => GeneratorPolicy.Identifier.IsMatch(n) && !n.StartsWith("sqlite_")).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return physical.Union(entities.Keys, StringComparer.OrdinalIgnoreCase).Order()
            .Where(n => n.Contains(keyword?.Trim() ?? "", StringComparison.OrdinalIgnoreCase)).Select(name =>
        {
            var model = entities.GetValueOrDefault(name);
            var fields = model?.Columns.Where(c => !c.IsIgnore)
                .ToDictionary(c => c.DbColumnName ?? c.PropertyName, StringComparer.OrdinalIgnoreCase);
            string[] expected = fields?.Keys.ToArray() ?? [];
            ColumnMetadata[] columns = !physical.Contains(name) ? [] : db.DbMaintenance.GetColumnInfosByTableName(name, false)
                .Select(c => new ColumnMetadata(c.DbColumnName, c.DataType, c.IsNullable, c.IsPrimarykey,
                    string.IsNullOrWhiteSpace(c.ColumnDescription)
                        ? fields?.GetValueOrDefault(c.DbColumnName)?.ColumnDescription ?? "" : c.ColumnDescription)).ToArray();
            var names = columns.Select(c => c.ColumnName);
            var links = names.Where(c => c.EndsWith("_id")).Select(c => new EntityLink(c, c switch
            {
                "parent_id" => name, "org_id" => "sys_org", "owner_user_id" => "sys_user",
                "task_id" => "sys_scheduled_task", "app_id" => "sys_open_api_app", "dataset_id" => "sys_report_dataset",
                "template_id" => "sys_print_template", _ => "sys_" + c[..^3]
            })).Where(l => entities.ContainsKey(l.RelatedTable)).ToArray();
            return new TableDiff(name, model?.EntityName, physical.Contains(name), columns,
                expected.Except(names, StringComparer.OrdinalIgnoreCase).ToArray(),
                names.Except(expected, StringComparer.OrdinalIgnoreCase).ToArray(), links);
        }).ToArray();
    }
}

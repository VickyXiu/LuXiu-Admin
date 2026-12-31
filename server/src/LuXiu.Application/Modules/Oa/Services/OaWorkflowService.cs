using Elsa.Common.Serialization;
using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Activities;
using Elsa.Workflows.Middleware.Activities;
using Elsa.Workflows.Middleware.Workflows;
using Elsa.Workflows.Models;
using Elsa.Workflows.Options;
using Elsa.Workflows.State;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Globalization;

namespace LuXiu.Application;

/// <summary>只启用进程内执行器。持久化、并发控制与事务性投递归审批单的租户事务管理。</summary>
internal static class OaWorkflowRegistration
{
    internal static void AddOaWorkflows(this IServiceCollection services)
    {
        // 不启动 Elsa 后台任务、HTTP 端点或文件锁。审批命令以数据库实例版本互斥。
        services.TryAddSingleton<Medallion.Threading.IDistributedLockProvider,
            Elsa.Common.DistributedHosting.DistributedLocks.NoopDistributedSynchronizationProvider>();
        services.AddSingleton<Elsa.Expressions.Contracts.IExpressionDescriptorRegistry,
            Elsa.Workflows.Management.Services.ExpressionDescriptorRegistry>();
        services.AddSingleton<Elsa.Expressions.Contracts.IExpressionDescriptorProvider,
            Elsa.Workflows.Management.Providers.DefaultExpressionDescriptorProvider>();
        services.CreateModule().UseWorkflows(feature =>
        {
            // 业务异常必须穿透至 Store.Atomic 回滚，不能吞成已持久化的工作流事故。
            feature.WorkflowExecutionPipeline = pipeline => pipeline.UseDefaultActivityScheduler();
            feature.ActivityExecutionPipeline = pipeline => pipeline.UseDefaultActivityInvoker();
        }).Apply();
        services.Configure<Elsa.Workflows.Management.Options.ManagementOptions>(options =>
            options.ActivityTypes.UnionWith(OaRuntimeService.ActivityTypes));
        services.AddSingleton<IActivityProvider, Elsa.Workflows.Management.Providers.TypedActivityProvider>();
        services.AddSingleton<IActivityDescriptorModifier, StaticSwitchInputs>();
        services.Configure<SerializationTypeOptions>(options => options.AddTypeAlias<OaParticipation>("OaParticipation"));
        services.AddScoped<OaWorkflowService>();
    }

    // Switch 的分支活动和表达式来自不可变发布版，不将委托或整棵定义作为实例输入持久化。
    private sealed class StaticSwitchInputs : IActivityDescriptorModifier
    {
        public void Modify(ActivityDescriptor descriptor)
        {
            if (descriptor.ClrType == typeof(Switch))
                descriptor.Inputs.Single(input => input.Name == nameof(Switch.Cases)).IsSerializable = false;
        }
    }
}

/// <summary>审批参与人、已发生的审批事实以及退回策略所需的历史。运行位置与汇聚状态只由 Elsa 管理。</summary>
internal sealed class OaParticipation
{
    public long[] Organizations { get; set; } = [];
    public long[] Positions { get; set; } = [];
    public Dictionary<string, long[]> Selections { get; set; } = [];
    public Dictionary<string, long[]> ApprovedBy { get; set; } = [];
    public HashSet<string> Reviewed { get; set; } = [];
    public HashSet<string> Completed { get; set; } = [];
    public HashSet<string> Waived { get; set; } = [];
    public Dictionary<string, List<int>> Branches { get; set; } = [];
}

/// <summary>从 Elsa 书签关联业务批次。只存关联标识，恢复时重新校验租户、发布版本和任务权限。</summary>
internal sealed record OaCheckpoint(WorkflowState? Workflow, OaParticipation Participation)
{
    internal IEnumerable<Bookmark> Bookmarks => Workflow?.Bookmarks ?? [];
    internal HashSet<string> Current => Bookmarks.Select(b => b.Metadata!["node"]).ToHashSet();
    internal IEnumerable<long> References(string kind) => Bookmarks
        .Where(b => b.Metadata!.ContainsKey(kind)).Select(b => long.Parse(b.Metadata![kind], CultureInfo.InvariantCulture));
    internal Bookmark? Find(string kind, long id) =>
        Bookmarks.SingleOrDefault(b => b.Metadata!.TryGetValue(kind, out var key) && key == id.ToString(CultureInfo.InvariantCulture));
}

/// <summary>按不可变发布版构建活动图，在同一审批单上持久化和恢复 Elsa 原生工作流状态。</summary>
public sealed class OaWorkflowService(IWorkflowRunner runner, IWorkflowStateSerializer serializer)
{
    private const string ParticipationKey = "oa.participation";

    internal OaCheckpoint Read(OaInstance row)
    {
        if (row.Id == 0) return new(null, new());
        var workflow = serializer.Deserialize(row.StateJson);
        if (workflow.Id != InstanceId(row.TenantId, row.Id) ||
            workflow.DefinitionId != row.DefinitionId.ToString(CultureInfo.InvariantCulture) ||
            workflow.DefinitionVersionId != row.ProcessVersionId.ToString(CultureInfo.InvariantCulture) ||
            workflow.DefinitionVersion != row.ProcessVersion ||
            !workflow.Properties.TryGetValue(ParticipationKey, out var value) || value is not OaParticipation participation)
            throw OaFlowService.Invalid();
        return new(workflow, participation);
    }

    internal string Write(OaCheckpoint checkpoint)
    {
        var workflow = checkpoint.Workflow ?? throw OaFlowService.Invalid();
        workflow.Properties[ParticipationKey] = checkpoint.Participation;
        return serializer.Serialize(workflow);
    }

    private static string InstanceId(long tenant, long id) => FormattableString.Invariant($"oa:{tenant}:{id}");

    internal WorkflowState Run(long tenant, OaInstance row, IActivity root, WorkflowState? state = null, Bookmark? resume = null)
    {
        var definition = new Workflow(root)
        {
            Id = "oa",
            Identity = new(row.DefinitionId.ToString(CultureInfo.InvariantCulture), row.ProcessVersion,
                row.ProcessVersionId.ToString(CultureInfo.InvariantCulture), tenant.ToString(CultureInfo.InvariantCulture))
        };
        var options = new RunWorkflowOptions
        {
            WorkflowInstanceId = InstanceId(tenant, row.Id),
            CorrelationId = row.SerialNo,
            ParentWorkflowInstanceId = row.ParentInstanceId is long parent ? InstanceId(tenant, parent) : null,
            BookmarkId = resume?.Id
        };
        // SqlSugar 的本地事务为同步边界。每次执行到空闲或完成即归还，不在事务中等待人或外部回调。
        var result = state == null ? runner.RunAsync(definition, options) : runner.RunAsync(definition, state, options);
        var next = result.GetAwaiter().GetResult().WorkflowState;
        if (next.Incidents.Count > 0 || next.SubStatus is not (WorkflowSubStatus.Suspended or WorkflowSubStatus.Finished))
            throw OaFlowService.Invalid();
        return next;
    }
}

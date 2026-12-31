using Elsa.Extensions;
using Fault = LuXiu.Core.Fault;
using Elsa.Workflows;
using Elsa.Workflows.Activities;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;
using System.Globalization;

namespace LuXiu.Application;

internal sealed partial class OaRuntime
{
    internal static readonly Type[] ActivityTypes =
    [
        typeof(Workflow), typeof(Sequence), typeof(If), typeof(Switch), typeof(Fork), typeof(Finish),
        typeof(Submission), typeof(Approval), typeof(SubProcess), typeof(CarbonCopy), typeof(EndProcess),
        typeof(Branch), typeof(Step), typeof(PublishCallbacks)
    ];

    private readonly OaWorkflows workflows;
    private OaCheckpoint checkpoint;
    private Action<OaRuntime>? command;
    private long? taskBatch, completedChild;
    private bool reenter;
    private HashSet<string>? skipOnEntry;

    // 由命令入口绑定目标任务。不同并行分支只恢复各自的书签，投票人的权限与版本仍在活动内校验。
    internal OaRuntime Target(OaTask task)
    {
        taskBatch = task.BatchId;
        return this;
    }

    internal void Apply(Action<OaRuntime> action)
    {
        var bookmark = taskBatch is long batch ? checkpoint.Find("batch", batch) ?? throw Closed()
            : checkpoint.Bookmarks.FirstOrDefault() ?? throw new Fault(ErrorCodes.OaInstanceClosed);
        ResumeAt(bookmark, action);
    }

    private void ResumeAt(Bookmark bookmark, Action<OaRuntime> action)
    {
        command = action;
        var next = workflows.Run(db.Owner, instance, Graph(), checkpoint.Workflow, bookmark);
        if (command != null) throw OaFlow.Invalid();
        if (reenter)
        {
            // 退回或跳转显式结束旧图，丢弃所有旧书签。仅此次重入跳过已完成或经干预豁免的前驱。
            skipOnEntry = [.. state.Completed, .. state.Waived];
            reenter = false;
            StartWorkflow();
        }
        else checkpoint = new(next, state);
    }

    private void StartWorkflow() => checkpoint = new(workflows.Run(db.Owner, instance, Graph()), state);

    // 设计器 DTO 只负责图定义。Sequence、Switch、Fork 的推进、分支汇聚和恢复完全交给 Elsa。
    private Sequence Graph() => SequenceOf("root", tree);

    private Sequence SequenceOf(string id, OaNodeInput[] sequence)
    {
        var result = new Sequence { Id = id };
        foreach (var node in sequence)
        {
            IActivity activity = node.Type switch
            {
                "START" => new Submission(this, node),
                "APPROVAL" => new Approval(this, node),
                "SUB_PROCESS" => new SubProcess(this, node),
                "CC" => new CarbonCopy(this, node),
                "END" => new EndProcess(this, node),
                "CONDITION" or "PARALLEL" or "INCLUSIVE" => Gateway(node),
                _ => throw OaFlow.Invalid()
            };
            activity.Id = $"node:{node.Key}";
            result.Activities.Add(node.Type == "START" ? activity :
                new If(() => skipOnEntry?.Contains(node.Key) != true) { Id = $"enter:{node.Key}", Then = activity });
        }
        return result;
    }

    private Sequence Gateway(OaNodeInput node)
    {
        IActivity Lane(int index)
        {
            var id = $"{node.Key}:{index}";
            return new Sequence
            {
                Id = $"lane:{id}",
                Activities =
                {
                    new Branch(this, node, index) { Id = $"branch:{id}" },
                    SequenceOf($"path:{id}", node.Branches![index].Nodes)
                }
            };
        }
        return new Sequence
        {
            Activities =
            {
                new Step(() => PreviewStep(node)) { Id = $"arrive:{node.Key}" },
                OaGateways.Build(node, data, state, Lane),
                new Step(() => state.Completed.Add(node.Key)) { Id = $"joined:{node.Key}" }
            }
        };
    }

    private sealed class Step(Action execute) : CodeActivity
    {
        protected override void Execute(ActivityExecutionContext context) => execute();
    }

    private sealed class Branch(OaRuntime run, OaNodeInput node, int index) : CodeActivity
    {
        protected override void Execute(ActivityExecutionContext context)
        {
            if (!run.state.Branches.TryGetValue(node.Key, out var selected))
                run.state.Branches[node.Key] = selected = [];
            if (selected.Contains(index)) return;
            selected.Add(index);
            if (run.preview == null && node.Type != "PARALLEL")
                run.Record("BRANCH", node.Key, targetNode: node.Branches![index].Nodes[0].Key);
        }
    }

    // 审批、发起人重提及同步子流程都是可恢复的阻塞活动。书签回调必须是可重建的实例方法。
    private abstract class Waiting(OaRuntime run, OaNodeInput node) : Activity
    {
        protected OaRuntime Owner { get; } = run;
        protected OaNodeInput Node { get; } = node;
        [Port] public Finish Stop { get; } = new() { Id = $"stop:{node.Key}" };

        protected abstract (string Kind, long Id)? Open();
        protected abstract bool Pending(IDictionary<string, string> metadata);

        protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
        {
            if (!Owner.PreviewStep(Node) && Open() is { } link)
            {
                context.CreateBookmark(Continue, new Dictionary<string, string>
                {
                    ["node"] = Node.Key, [link.Kind] = link.Id.ToString(CultureInfo.InvariantCulture)
                });
                return;
            }
            await Complete(context);
        }

        protected async ValueTask Continue(ActivityExecutionContext context)
        {
            var metadata = context.Bookmarks.Single().Metadata!;
            var apply = Owner.command ?? throw OaFlow.Invalid();
            Owner.command = null;
            apply(Owner);
            if (Owner.reenter || Owner.instance.FinishedAt.HasValue)
                await context.ScheduleActivityAsync(Stop);
            else if (Pending(metadata))
                context.CreateBookmark(Continue, metadata);
            else
                await Complete(context);
        }

        private ValueTask Complete(ActivityExecutionContext context)
        {
            Owner.state.Completed.Add(Node.Key);
            return context.CompleteActivityAsync();
        }
    }

    private sealed class Submission(OaRuntime run, OaNodeInput node) : Waiting(run, node)
    {
        protected override (string, long)? Open() => Owner.instance.Status == "RETURNED" ? ("submit", Owner.instance.Id) : null;
        protected override bool Pending(IDictionary<string, string> metadata) => Owner.instance.Status == "RETURNED";
    }

    private sealed class Approval(OaRuntime run, OaNodeInput node) : Waiting(run, node)
    {
        protected override (string, long)? Open() => Owner.OpenBatch(Node) is long batch ? ("batch", batch) : null;

        protected override bool Pending(IDictionary<string, string> metadata)
        {
            var batch = long.Parse(metadata["batch"], CultureInfo.InvariantCulture);
            return Owner.tasks.Any(task => task.BatchId == batch && task.FinishedAt == null);
        }
    }

    private sealed class SubProcess(OaRuntime run, OaNodeInput node) : Waiting(run, node)
    {
        protected override (string, long)? Open() => Owner.StartChild(Node) is long id ? ("child", id) : null;
        protected override bool Pending(IDictionary<string, string> metadata) =>
            Owner.completedChild != long.Parse(metadata["child"], CultureInfo.InvariantCulture);
    }

    private sealed class CarbonCopy(OaRuntime run, OaNodeInput node) : CodeActivity
    {
        protected override void Execute(ActivityExecutionContext context)
        {
            if (run.PreviewStep(node)) return;
            var recipients = run.people.Resolve(node);
            if (recipients.Length > 0) run.Copy(node.Key, recipients, null, null);
            else run.Record("AUTO_PASS", node.Key);
            run.state.Completed.Add(node.Key);
        }
    }

    private sealed class EndProcess(OaRuntime run, OaNodeInput node) : CodeActivity
    {
        protected override void Execute(ActivityExecutionContext context)
        {
            if (run.PreviewStep(node)) return;
            run.state.Completed.Add(node.Key);
            run.Finish("APPROVED");
        }
    }

    // 回调只在本地事务内写入 CAP 发件箱，投递由消费者在提交后执行。
    private sealed class PublishCallbacks(OaRuntime run) : CodeActivity
    {
        protected override void Execute(ActivityExecutionContext context) =>
            run.hooks.Enqueue(run.db, run.published, run.instance, run.events, run.now);
    }
}

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace LuXiu.Application;

/// <summary>发起人需要手动指定办理人的节点。</summary>
public sealed record OaSelection(string NodeKey, string Name, string Type);

/// <summary>当前可发起版本、发起人可见字段及自选节点。</summary>
public sealed record OaStartForm(OaVersion Version, JsonElement[] Fields, Dictionary<string, string> FieldPermissions,
    OaSelection[] Selections);

/// <summary>发起时显式提交所见的发布版本，发布变动时拒绝套用其他版本。</summary>
public sealed record OaStartInput([Required] long? DefinitionId, [Required] int? ProcessVersion, [Required] string Title,
    [Required] Dictionary<string, JsonElement> Data, Dictionary<string, long[]>? Selections, string? BusinessKey, string? BusinessType);

/// <summary>退回发起人后按原版本修改并重新提交。</summary>
public sealed record OaResubmitInput([Required] int? Version, [Required] Dictionary<string, JsonElement> Data,
    Dictionary<string, long[]>? Selections, string? Comment);

/// <summary>已发布流程图的只读节点状态。</summary>
[JsonConverter(typeof(JsonStringEnumConverter<OaGraphStatus>))]
public enum OaGraphStatus
{
    /// <summary>尚未到达或当前路径未选中。</summary>
    [JsonStringEnumMemberName("PENDING")] Pending,
    /// <summary>节点已通过或网关已分派。</summary>
    [JsonStringEnumMemberName("PASSED")] Passed,
    /// <summary>正在办理，或已退回发起人修改。</summary>
    [JsonStringEnumMemberName("CURRENT")] Current,
    /// <summary>在此节点拒绝办结。</summary>
    [JsonStringEnumMemberName("REJECTED")] Rejected
}

/// <summary>只读流程图节点。Key 同时用作画布节点标识。</summary>
public sealed record OaGraphNode(string Key, string Type, string Name, OaGraphStatus Status);

/// <summary>有向连线。网关出口带从零开始的分支序号，其他连线的 BranchIndex 为空。</summary>
public sealed record OaGraphEdge(string SourceNodeId, string TargetNodeId, int? BranchIndex);

/// <summary>发起时发布的流程拓扑与本轮进度，不包含选人、条件和字段权限配置。</summary>
public sealed record OaFlowGraph(OaGraphNode[] Nodes, OaGraphEdge[] Edges);

/// <summary>审批单详情。字段结构与数据均已按查看范围裁剪。</summary>
public sealed record OaInstanceDetail(OaInstance Instance, JsonElement[] Fields, Dictionary<string, string> FieldPermissions,
    Dictionary<string, JsonElement> Data, OaTask[] Tasks, OaRecord[] Records, OaCc[] Copies,
    bool CanPrint, OaSelection[] Selections, OaFlowGraph FlowGraph, OaActionPolicy? ActionPolicy, OaChildLink[] Children);

/// <summary>本租户此审批单派生的子流程。查看子流程仍须通过独立授权。</summary>
public sealed record OaChildLink(long InstanceId, string NodeKey, string Status);

/// <summary>评论与要提醒的本单参与人。</summary>
public sealed record OaCommentInput([Required] string Content, long[]? MentionUserIds);

/// <summary>监控人强制转办，版本为审批单版本。</summary>
public sealed record OaForceTransferInput([Required] int? Version, [Required] long? TaskId,
    [Required] long? TargetUserId, [Required] string Reason);

/// <summary>监控人终止流程。</summary>
public sealed record OaTerminateInput([Required] int? Version, [Required] string Reason);

/// <summary>监控人跳转到冻结版本的指定节点。</summary>
public sealed record OaJumpInput([Required] int? Version, [Required] string TargetNodeKey, [Required] string Reason);

/// <summary>流程节点超时次数。</summary>
public sealed record OaTimeoutRank(long DefinitionId, string ProcessName, string NodeKey, string NodeName, int Count);

/// <summary>申请量、通过率（通过占已通过或已拒绝的百分比）、已办结平均用时与超时排行。</summary>
public sealed record OaStatistics(int Started, int Approved, int Rejected, decimal? ApprovalRate,
    decimal? AverageHours, OaTimeoutRank[] Timeouts);

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace LuXiu.Application;

/// <summary>节点超时策略。ESCALATE 指定接收人或按 MANAGER 转当前办理人上级。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OaSla([Required] decimal? Hours, [Required] string Action, string? EscalateTo, long? TargetUserId);

/// <summary>子流程引用。SYNC 等待子流程办结，ASYNC 启动后继续。字段映射从子表单键指向父表单键。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OaSubProcess([Required] long? DefinitionId, [Required] string Mode, Dictionary<string, string>? FieldMap);

/// <summary>流程回调，密钥仅写。修改地址时必须重新设置密钥。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OaWebhookInput([Required] string Url, string? Secret, [Required] string[] Events);

/// <summary>管理详情中的回调配置。</summary>
public sealed record OaWebhookInfo(string Url, string[] Events, bool HasSecret);

/// <summary>脱敏投递结果。</summary>
public sealed record OaAttempt(DateTime At, string Result);

/// <summary>流程草稿克隆为新定义，独立设置启停状态，不复制回调。</summary>
public sealed record OaCloneInput([Required] string Code, [Required] string Name, [Required] int? Status, [Required] int? Version);

/// <summary>预览本次发起的预计路径，所用数据与实际发起相同。</summary>
public sealed record OaPreviewInput([Required] int? ProcessVersion, [Required] Dictionary<string, JsonElement> Data,
    Dictionary<string, long[]>? Selections, string? BusinessKey, string? BusinessType);

/// <summary>办理人或抄送人。</summary>
public sealed record OaPerson(long Id, string Name);

/// <summary>预计执行节点，分别列出待审批、自动同意及去重跳过的人员，以及网关命中的分支序号和嵌套子流程链。</summary>
public sealed record OaRouteStep(string NodeKey, string Name, string Type, string? Mode, OaPerson[] Approvers,
    OaPerson[] Copies, OaPerson[] AutoApproved, OaPerson[] AutoSkipped, int[] Branches, OaRouteStep[] Children);

/// <summary>当前节点的按钮与签名策略，具体操作仍校验角色权限及任务状态。</summary>
public sealed record OaActionPolicy(string NodeKey, string[]? AllowedActions, bool? SignatureRequired, bool? CandidatePool);

/// <summary>本租户此审批单派生的子流程。查看子流程仍须通过独立授权。</summary>
public sealed record OaChildLink(long InstanceId, string NodeKey, string Status);

/// <summary>批量办理的单个待办版本。</summary>
public sealed record OaBatchItem([Required] long? TaskId, [Required] int? Version);

/// <summary>批量同意，各项独立提交。</summary>
public sealed record OaBatchInput([Required] OaBatchItem[] Items, string? Comment);

/// <summary>批量办理单项结果。跳过或失败时返回原因码。</summary>
public sealed record OaBatchResult(long TaskId, string Status, string? ErrorCode);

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

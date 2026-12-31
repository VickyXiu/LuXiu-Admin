using System.ComponentModel.DataAnnotations;

namespace LuXiu.Application;

/// <summary>发布流程、撤回申请、催办或拒绝时所用的版本与意见。</summary>
public sealed record OaActionInput([Required] int? Version, string? Comment);

/// <summary>同意时可同时提交当前节点可编辑的字段。</summary>
public sealed record OaApproveInput([Required] int? Version, string? Comment, Dictionary<string, JsonElement>? Data,
    long[]? AttachmentIds, long? SignatureFileId);

/// <summary>拒绝时的意见、佐证和签名。</summary>
public sealed record OaRejectInput([Required] int? Version, string? Comment, long[]? AttachmentIds, long? SignatureFileId);

/// <summary>转办、委派或加签的接收人。</summary>
public sealed record OaAssignInput([Required] int? Version, [Required] long? TargetUserId, string? Comment);

/// <summary>减签时明确指定要移除的尚未办理的任务。</summary>
public sealed record OaRemoveSignInput([Required] int? Version, [Required] long? TargetTaskId, string? Comment);

/// <summary>可退回的发起或历史审批节点。</summary>
public sealed record OaReturnNode(string Key, string Name, string Type);

/// <summary>退回当前执行路径上可到达的历史节点。</summary>
public sealed record OaReturnInput([Required] int? Version, [Required] string TargetNodeKey, string? Comment, long[]? AttachmentIds, long? SignatureFileId);

/// <summary>将当前节点可见内容抄送给指定人员。</summary>
public sealed record OaCcInput([Required] int? Version, [Required] long[] RecipientIds, string? Comment);

/// <summary>个人任务及其审批单摘要。</summary>
public sealed record OaTaskItem(OaTask Task, OaInstance Instance);

/// <summary>个人抄送及其审批单摘要。</summary>
public sealed record OaCcItem(OaCc Cc, OaInstance Instance);

/// <summary>批量办理的单个待办版本。</summary>
public sealed record OaBatchItem([Required] long? TaskId, [Required] int? Version);

/// <summary>批量同意，各项独立提交。</summary>
public sealed record OaBatchInput([Required] OaBatchItem[] Items, string? Comment);

/// <summary>批量办理单项结果。跳过或失败时返回原因码。</summary>
public sealed record OaBatchResult(long TaskId, string Status, string? ErrorCode);

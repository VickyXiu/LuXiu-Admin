using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace LuXiu.Application;

/// <summary>选人规则。指定账号、角色、岗位使用 Ids，主管层级从 1 开始。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OaSelector([Required] string Type, long[]? Ids, int? Levels)
{
    /// <summary>FORM_USER 引用的人员、整数或下拉选择字段键。</summary>
    public string? Field { get; init; }
    /// <summary>MANAGER_CHAIN 连续上溯到此角色（含），与 Levels、UntilPositionId 互斥。</summary>
    public long? UntilRoleId { get; init; }
    /// <summary>MANAGER_CHAIN 连续上溯到此岗位（含），与 Levels、UntilRoleId 互斥。</summary>
    public long? UntilPositionId { get; init; }
}

/// <summary>条件来源为 FIELD、DICT、ORG 或 POSITION，多条件同时满足。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OaCondition([Required] string Source, string? Field, [Required] string Operator, [Required] string Value, string? DictCode);

/// <summary>条件分支按优先级升序匹配，最后一个分支的条件必须为空。并行分支不设置优先级和条件。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OaBranch(int? Priority, OaCondition[]? Conditions, [Required] OaNodeInput[] Nodes);

/// <summary>有序流程树节点，分支结束后回到父序列。禁止跳转引用。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OaNodeInput([Required] string Key, [Required] string Name, [Required] string Type, OaSelector? Selector, string? EmptyPolicy,
    string? Mode, int? Ratio, Dictionary<string, string>? FieldPermissions, OaBranch[]? Branches)
{
    /// <summary>若发起人是审批人，AUTO_APPROVE 自动通过本人票，MANAGER 转发起人的直属主管。</summary>
    public string? SelfPolicy { get; init; }
    /// <summary>跳过上一个审批节点中已同意的相同办理人。</summary>
    public bool? SkipRepeated { get; init; }
    /// <summary>退回发起人后的重提策略 RESTART 或 DIRECT_BACK。</summary>
    public string? ResubmitMode { get; init; }
    /// <summary>可用动作白名单，仍须拥有相应权限。</summary>
    public string[]? AllowedActions { get; init; }
    /// <summary>同意、拒绝和退回时须附本人签名图片。</summary>
    public bool? SignatureRequired { get; init; }
    /// <summary>OR 节点是否需要先签收再办理。</summary>
    public bool? CandidatePool { get; init; }
    /// <summary>超时规则。</summary>
    public OaSla? Sla { get; init; }
    /// <summary>仅 SUB_PROCESS 节点使用。</summary>
    public OaSubProcess? SubProcess { get; init; }
}

/// <summary>流程草稿。保存不改变已发布的版本内容。</summary>
public sealed record OaDefinitionInput([Required] string Code, [Required] string Name, [Required] string Category, long? FormId,
    long? PrintTemplateId, [Required] int? Status, [Required] OaNodeInput[] Nodes, string? Remark, int? Version,
    [Required] string BindingMode, string? BusinessType, string? DetailRoute)
{
    /// <summary>编辑时省略保留现有回调，显式 null 清除，密钥不回显。</summary>
    public OaWebhookInput? Webhook { get; init { field = value; WebhookSpecified = true; } }
    internal bool WebhookSpecified { get; private init; }
}

/// <summary>按当前版本变更启停状态。</summary>
public sealed record OaStatusInput([Required] int? Status, [Required] int? Version);

/// <summary>流程草稿及节点树。</summary>
public sealed record OaDefinitionDetail(OaDefinition Definition, OaNodeInput[] Nodes, OaWebhookInfo? Webhook);

/// <summary>已发布流程、冻结的表单结构和绑定的打印模板快照名称。</summary>
public sealed record OaVersionDetail(OaVersion Version, OaNodeInput[] Nodes, JsonElement[] Fields, string? PrintTemplateName);

/// <summary>流程设计可选对象，仅含标识、名称和编码。</summary>
public sealed record OaOption(long Id, string Name, string Code);

/// <summary>审批条件可引用的字典类型。</summary>
/// <param name="Value">条件引用的字典编码。</param>
/// <param name="Label">当前请求语言的字典名称。</param>
public sealed record OaDictionaryOption(string Value, string Label);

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

/// <summary>离岗代理。生效时间为左闭右开的 UTC 区间。</summary>
public sealed record OaDelegateInput([Required] long? AgentId, [Required] DateTime? StartsAt, [Required] DateTime? EndsAt,
    [Required] int? Status, string? Remark, int? Version);

/// <summary>个人任务及其审批单摘要。</summary>
public sealed record OaTaskItem(OaTask Task, OaInstance Instance);

/// <summary>个人抄送及其审批单摘要。</summary>
public sealed record OaCcItem(OaCc Cc, OaInstance Instance);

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

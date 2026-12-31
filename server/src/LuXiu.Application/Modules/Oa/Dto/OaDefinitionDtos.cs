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

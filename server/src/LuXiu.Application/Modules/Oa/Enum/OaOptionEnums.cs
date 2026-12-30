namespace LuXiu.Application;

/// <summary>审批流程绑定方式。</summary>
[DictEnum("oa_binding_mode")]
public enum OaBindingModeEnum
{
    /// <summary>动态表单。</summary>
    [Option("FORM_SCHEMA", "动态表单", "Dynamic form", "")] FormSchema,
    /// <summary>站内业务页面。</summary>
    [Option("CUSTOM_ROUTE", "站内业务页面", "Internal business page", "")] CustomRoute,
}

/// <summary>审批节点类型。</summary>
[DictEnum("oa_node_type")]
public enum OaNodeTypeEnum
{
    /// <summary>审批。</summary>
    [Option("APPROVAL", "审批", "Approval", "")] Approval,
    /// <summary>抄送。</summary>
    [Option("CC", "抄送", "Copy", "")] Cc,
    /// <summary>条件分支。</summary>
    [Option("CONDITION", "条件分支", "Conditional split", "")] Condition,
    /// <summary>并行分支。</summary>
    [Option("PARALLEL", "并行分支", "Parallel split", "")] Parallel,
    /// <summary>包容分支。</summary>
    [Option("INCLUSIVE", "包容分支", "Inclusive branch", "")] Inclusive,
    /// <summary>子流程。</summary>
    [Option("SUB_PROCESS", "子流程", "Subprocess", "")] SubProcess,
}

/// <summary>审批选人方式。</summary>
[DictEnum("oa_selector_type")]
public enum OaSelectorTypeEnum
{
    /// <summary>指定人员。</summary>
    [Option("USER", "指定人员", "Specific people", "")] User,
    /// <summary>第 N 级主管。</summary>
    [Option("MANAGER", "第 N 级主管", "Manager at level N", "")] Manager,
    /// <summary>连续多级主管。</summary>
    [Option("MANAGER_CHAIN", "连续多级主管", "Management chain", "")] ManagerChain,
    /// <summary>按表单字段选人。</summary>
    [Option("FORM_USER", "按表单字段选人", "People from a form field", "")] FormUser,
    /// <summary>按角色。</summary>
    [Option("ROLE", "按角色", "By role", "")] Role,
    /// <summary>按岗位。</summary>
    [Option("POSITION", "按岗位", "By position", "")] Position,
    /// <summary>组织负责人。</summary>
    [Option("ORG_LEADER", "组织负责人", "Organization lead", "")] OrgLeader,
    /// <summary>发起人自选。</summary>
    [Option("SELF_SELECT", "发起人自选", "Chosen by requester", "")] SelfSelect,
}

/// <summary>主管链终止条件。</summary>
[DictEnum("oa_chain_end")]
public enum OaChainEndEnum
{
    /// <summary>按层级。</summary>
    [Option("LEVELS", "按层级", "Number of levels", "")] Levels,
    /// <summary>直至指定角色。</summary>
    [Option("ROLE", "直至指定角色", "Up to role", "")] Role,
    /// <summary>直至指定岗位。</summary>
    [Option("POSITION", "直至指定岗位", "Up to position", "")] Position,
}

/// <summary>审批人为空时的处理方式。</summary>
[DictEnum("oa_empty_policy")]
public enum OaEmptyPolicyEnum
{
    /// <summary>转直属主管。</summary>
    [Option("MANAGER", "转直属主管", "Send to direct manager", "")] Manager,
    /// <summary>转管理员。</summary>
    [Option("ADMIN", "转管理员", "Send to administrator", "")] Admin,
    /// <summary>自动通过。</summary>
    [Option("AUTO_PASS", "自动通过", "Automatically approve", "")] AutoPass,
}

/// <summary>多人审批方式。</summary>
[DictEnum("oa_approval_mode")]
public enum OaApprovalModeEnum
{
    /// <summary>或签。</summary>
    [Option("OR", "或签", "Any one approver", "")] Any,
    /// <summary>会签。</summary>
    [Option("AND", "会签", "All approvers", "")] All,
    /// <summary>比例签。</summary>
    [Option("RATIO", "比例签", "By percentage", "")] Ratio,
    /// <summary>依次审批。</summary>
    [Option("SEQ", "依次审批", "Sequential approval", "")] Sequential,
}

/// <summary>审批字段权限。</summary>
[DictEnum("oa_field_access")]
public enum OaFieldAccessEnum
{
    /// <summary>可编辑。</summary>
    [Option("EDIT", "可编辑", "Edit", "")] Edit,
    /// <summary>只读。</summary>
    [Option("READONLY", "只读", "Read only", "")] Readonly,
    /// <summary>隐藏。</summary>
    [Option("HIDDEN", "隐藏", "Hidden", "")] Hidden,
}

/// <summary>发起人自审策略。</summary>
[DictEnum("oa_self_policy")]
public enum OaSelfPolicyEnum
{
    /// <summary>本人票自动同意。</summary>
    [Option("AUTO_APPROVE", "本人票自动同意", "Approve their own vote automatically", "")] AutoApprove,
    /// <summary>转直属主管。</summary>
    [Option("MANAGER", "转直属主管", "Send to direct manager", "")] Manager,
}

/// <summary>审批退回重提方式。</summary>
[DictEnum("oa_resubmit_mode")]
public enum OaResubmitModeEnum
{
    /// <summary>从头审批。</summary>
    [Option("RESTART", "从头审批", "Restart workflow", "")] Restart,
    /// <summary>直达退回节点。</summary>
    [Option("DIRECT_BACK", "直达退回节点", "Resume at returning step", "")] DirectBack,
}

/// <summary>审批超时动作。</summary>
[DictEnum("oa_timeout_action")]
public enum OaTimeoutActionEnum
{
    /// <summary>提醒办理。</summary>
    [Option("REMIND", "提醒办理", "Send a reminder", "")] Remind,
    /// <summary>升级转办。</summary>
    [Option("ESCALATE", "升级转办", "Escalate", "")] Escalate,
    /// <summary>自动同意。</summary>
    [Option("AUTO_APPROVE", "自动同意", "Approve automatically", "")] AutoApprove,
    /// <summary>自动拒绝。</summary>
    [Option("AUTO_REJECT", "自动拒绝", "Reject automatically", "")] AutoReject,
}

/// <summary>审批超时升级对象。</summary>
[DictEnum("oa_escalate_to")]
public enum OaEscalateToEnum
{
    /// <summary>办理人直属主管。</summary>
    [Option("MANAGER", "办理人直属主管", "Assignee’s manager", "")] Manager,
    /// <summary>指定人员。</summary>
    [Option("USER", "指定人员", "Specific user", "")] User,
}

/// <summary>子流程执行方式。</summary>
[DictEnum("oa_sub_mode")]
public enum OaSubModeEnum
{
    /// <summary>同步等待。</summary>
    [Option("SYNC", "同步等待", "Wait for completion", "")] Sync,
    /// <summary>异步执行。</summary>
    [Option("ASYNC", "异步执行", "Run independently", "")] Async,
}

/// <summary>审批节点操作。</summary>
[DictEnum("oa_step_action")]
public enum OaStepActionEnum
{
    /// <summary>同意。</summary>
    [Option("APPROVE", "同意", "Approve", "")] Approve,
    /// <summary>拒绝。</summary>
    [Option("REJECT", "拒绝", "Reject", "")] Reject,
    /// <summary>退回。</summary>
    [Option("RETURN", "退回", "Return", "")] Return,
    /// <summary>转办。</summary>
    [Option("TRANSFER", "转办", "Transfer", "")] Transfer,
    /// <summary>委派。</summary>
    [Option("DELEGATE", "委派", "Delegate", "")] Delegate,
    /// <summary>前加签。</summary>
    [Option("ADD_BEFORE", "前加签", "Add prior approver", "")] AddBefore,
    /// <summary>后加签。</summary>
    [Option("ADD_AFTER", "后加签", "Add subsequent approver", "")] AddAfter,
    /// <summary>减签。</summary>
    [Option("REMOVE_SIGN", "减签", "Remove approver", "")] RemoveSign,
    /// <summary>抄送。</summary>
    [Option("CC", "抄送", "Send copy", "")] Cc,
    /// <summary>签收。</summary>
    [Option("CLAIM", "签收", "Claim", "")] Claim,
    /// <summary>反签收。</summary>
    [Option("UNCLAIM", "反签收", "Release claim", "")] Unclaim,
}

/// <summary>审批条件来源。</summary>
[DictEnum("oa_condition_source")]
public enum OaConditionSourceEnum
{
    /// <summary>数值字段。</summary>
    [Option("FIELD", "数值字段", "Number field", "")] Field,
    /// <summary>字典选项。</summary>
    [Option("DICT", "字典选项", "Dictionary option", "")] Dict,
    /// <summary>发起人组织。</summary>
    [Option("ORG", "发起人组织", "Requester organization", "")] Org,
    /// <summary>发起人岗位。</summary>
    [Option("POSITION", "发起人岗位", "Requester position", "")] Position,
}

/// <summary>审批条件运算符。</summary>
[DictEnum("oa_condition_operator")]
public enum OaConditionOperatorEnum
{
    /// <summary>等于。</summary>
    [Option("EQ", "等于", "Equals", "")] Equal,
    /// <summary>不等于。</summary>
    [Option("NE", "不等于", "Does not equal", "")] NotEqual,
    /// <summary>大于。</summary>
    [Option("GT", "大于", "Greater than", "")] GreaterThan,
    /// <summary>大于等于。</summary>
    [Option("GE", "大于等于", "At least", "")] GreaterOrEqual,
    /// <summary>小于。</summary>
    [Option("LT", "小于", "Less than", "")] LessThan,
    /// <summary>小于等于。</summary>
    [Option("LE", "小于等于", "At most", "")] LessOrEqual,
}

/// <summary>审批干预操作。</summary>
[DictEnum("oa_intervention_action")]
public enum OaInterventionActionEnum
{
    /// <summary>强制转办。</summary>
    [Option("force-transfer", "强制转办", "Force transfer", "")] ForceTransfer,
    /// <summary>跳转节点。</summary>
    [Option("jump", "跳转节点", "Jump to node", "")] Jump,
    /// <summary>强制终止。</summary>
    [Option("terminate", "强制终止", "Terminate", "")] Terminate,
}

/// <summary>审批任务状态。</summary>
[DictEnum("oa_task_state")]
public enum OaTaskStateEnum
{
    /// <summary>待办理。</summary>
    [Option("PENDING", "待办理", "Pending", "")] Pending,
    /// <summary>他人已签收。</summary>
    [Option("RESERVED", "他人已签收", "Claimed by another user", "")] Reserved,
    /// <summary>已通过。</summary>
    [Option("APPROVED", "已通过", "Approved", "")] Approved,
    /// <summary>已拒绝。</summary>
    [Option("REJECTED", "已拒绝", "Rejected", "")] Rejected,
    /// <summary>已退回。</summary>
    [Option("RETURNED", "已退回", "Returned", "")] Returned,
    /// <summary>等待委派或前加签。</summary>
    [Option("BLOCKED", "等待委派或前加签", "Waiting for delegate or prior review", "")] Blocked,
    /// <summary>等待后加签。</summary>
    [Option("AFTER", "等待后加签", "Waiting for additional review", "")] After,
    /// <summary>已减签。</summary>
    [Option("REMOVED", "已减签", "Removed", "")] Removed,
    /// <summary>已取消。</summary>
    [Option("CANCELLED", "已取消", "Cancelled", "")] Cancelled,
}

/// <summary>审批实例状态。</summary>
[DictEnum("oa_instance_state")]
public enum OaInstanceStateEnum
{
    /// <summary>审批中。</summary>
    [Option("RUNNING", "审批中", "In review", "")] Running,
    /// <summary>已退回。</summary>
    [Option("RETURNED", "已退回", "Returned", "")] Returned,
    /// <summary>已通过。</summary>
    [Option("APPROVED", "已通过", "Approved", "")] Approved,
    /// <summary>已拒绝。</summary>
    [Option("REJECTED", "已拒绝", "Rejected", "")] Rejected,
    /// <summary>已撤回。</summary>
    [Option("WITHDRAWN", "已撤回", "Withdrawn", "")] Withdrawn,
    /// <summary>已终止。</summary>
    [Option("TERMINATED", "已终止", "Terminated", "")] Terminated,
}

/// <summary>审批抄送阅读状态。</summary>
[DictEnum("oa_cc_unread")]
public enum OaCcUnreadEnum
{
    /// <summary>未读。</summary>
    [Option("true", "未读", "Unread", "")] Unread,
    /// <summary>已读。</summary>
    [Option("false", "已读", "Read", "")] Read,
}

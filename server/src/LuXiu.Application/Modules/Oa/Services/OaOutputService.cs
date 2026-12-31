namespace LuXiu.Application;

/// <summary>打印和导出只接受已裁剪的字段，枚举标签来自发布时的表单。</summary>
internal static class OaOutputService
{
    internal static string Status(string state, bool en) => state switch
    {
        "APPROVED" => en ? "Approved" : "已通过",
        "RETURNED" => en ? "Returned" : "已退回",
        "REJECTED" => en ? "Rejected" : "已拒绝",
        "WITHDRAWN" => en ? "Withdrawn" : "已撤回",
        "RUNNING" => en ? "In progress" : "审批中",
        "TERMINATED" => en ? "Terminated" : "已终止",
        _ => throw OaFlowService.Invalid()
    };

    internal static Dictionary<long, string> Accounts(Store db, IEnumerable<long> ids) =>
        ids.Distinct().Chunk(500).SelectMany(batch => db.Rows<User>().Where(u => batch.Contains(u.Id))
            .Select(u => new { u.Id, u.RealName }).ToList()).ToDictionary(u => u.Id, u => u.RealName);

    internal static IEnumerable<long> UserIds(IEnumerable<OaFormService.Field> fields, Dictionary<string, JsonElement> data) =>
        fields.Where(f => f.Kind == "user" && data.ContainsKey(f.Key)).SelectMany(f => OaFormService.UserIds(data[f.Key]));

    internal static object? Value(OaFormService.Field field, JsonElement value, bool en, Dictionary<long, string> users)
    {
        if (value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
        string Choice(JsonElement item) => field.Options!.First(o => JsonElement.DeepEquals(o.Value, item)).Label;
        return field.Kind switch
        {
            "select" when field.Multiple == true => string.Join(", ", value.EnumerateArray().Select(Choice)),
            "select" => Choice(value),
            "user" => string.Join(", ", OaFormService.UserIds(value).Where(users.ContainsKey).Select(id => users[id])),
            "switch" when value.GetBoolean() => en ? "Yes" : "是",
            "switch" => en ? "No" : "否",
            "integer" => value.GetInt64(),
            _ => OaFormService.Text(value)
        };
    }

    internal static string Action(string action, bool en) => action switch
    {
        "START" => en ? "Started" : "发起",
        "RESUBMIT" => en ? "Resubmitted" : "重新提交",
        "WITHDRAW" => en ? "Withdraw" : "撤回",
        "REMIND" => en ? "Reminder" : "催办",
        "CC" => en ? "Copied" : "抄送",
        "CC_READ" => en ? "Copy read" : "阅读抄送",
        "AUTO_PASS" => en ? "Automatic approval" : "无人自动通过",
        "AUTO_DELEGATE" => en ? "Automatic delegation" : "离岗代理",
        "APPROVE" => en ? "Approved" : "同意",
        "REJECT" => en ? "Rejected" : "拒绝",
        "APPROVED" => en ? "Completed" : "通过办结",
        "REJECTED" => en ? "Rejected and closed" : "拒绝办结",
        "WITHDRAWN" => en ? "Withdrawn" : "撤回办结",
        "TERMINATED" => en ? "Terminated" : "终止办结",
        "TRANSFER" => en ? "Transferred" : "转办",
        "DELEGATE" => en ? "Delegated" : "委派",
        "RESUME" => en ? "Resumed" : "恢复办理",
        "RETURN" => en ? "Returned" : "退回",
        "ADD_BEFORE" => en ? "Added earlier signer" : "前加签",
        "ADD_AFTER" => en ? "Added later signer" : "后加签",
        "REMOVE_SIGN" => en ? "Removed signer" : "减签",
        "BRANCH" => en ? "Branch" : "分支",
        "SUB_START" => en ? "Subprocess started" : "发起子流程",
        "SUB_END" => en ? "Subprocess completed" : "子流程结束",
        "SUB_REJECT" => en ? "Subprocess unsuccessful" : "子流程未通过",
        "AUTO_APPROVE" => en ? "Automatically approved" : "自动同意",
        "AUTO_REJECT" => en ? "Automatically rejected" : "自动拒绝",
        "AUTO_SKIP" => en ? "Auto-skipped (duplicate)" : "自动去重跳过",
        "TIMEOUT" => en ? "Timed out" : "超时",
        "ESCALATE" => en ? "Escalated" : "升级转办",
        "CLAIM" => en ? "Claimed" : "签收",
        "UNCLAIM" => en ? "Unclaimed" : "反签收",
        "FORCE_TRANSFER" => en ? "Reassigned by administrator" : "强制转办",
        "TERMINATE" => en ? "Terminated by administrator" : "强制终止",
        "JUMP" => en ? "Jumped to step" : "节点跳转",
        _ => throw OaFlowService.Invalid()
    };
}

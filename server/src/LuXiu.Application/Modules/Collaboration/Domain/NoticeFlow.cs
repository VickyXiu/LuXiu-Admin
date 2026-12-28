namespace LuXiu.Application;

/// <summary>公告的编辑版本、可用操作与发布状态流转。</summary>
public static class NoticeFlow
{
    /// <summary>按权限、状态和受众资格计算当前可执行的操作。</summary>
    public static IEnumerable<string> Actions(Notice n, Func<string, bool> has, Func<Notice, bool> canRead)
    {
        if (n.Status is "DRAFT" or "APPROVED" or "RECONFIRM" && has("edit")) yield return "edit";
        if (n.Status == "DRAFT" && has("edit")) yield return "delete";
        if (n.Status == "DRAFT" && n.PublishMode == "APPROVAL" && has("approve")) yield return "approve";
        if (has("publish") && (n.Status is "APPROVED" or "RECONFIRM" || n.Status == "DRAFT" && n.PublishMode == "DIRECT"))
        {
            yield return "publish";
            yield return "schedule";
        }
        if (n.Status is "SCHEDULED" or "RECONFIRM" && has("publish")) yield return "cancelSchedule";
        if (n.Status == "PUBLISHED" && has("withdraw")) yield return "withdraw";
        if (n.ReceiptMode == "MANUAL" && !n.Confirmed && canRead(n)) yield return "confirmReceipt";
        if (n.Status is "PUBLISHED" or "WITHDRAWN" && n.ReceiptMode != "NONE" && has("receipts.view")) yield return "viewReceipts";
    }

    /// <summary>校验记录版本，以及审批和发布使用的正文版本。</summary>
    public static void Ensure(Notice row, int? version, int? contentVersion, bool requireContent)
    {
        if (version == null || requireContent && contentVersion == null) throw new Fault(ErrorCodes.NoticeVersionRequired);
        if (contentVersion.HasValue && contentVersion != row.ContentVersion) throw new Fault(ErrorCodes.NoticeContentConflict);
        if (version != row.Version) throw Fault.Conflict();
    }

    internal static object Revision(Notice row) => new { row.Title, row.Content, row.ContentFormat, row.NoticeType,
        row.Priority, row.PublishMode, row.ReceiptMode, row.AudienceType, row.AudienceJson, Files = string.Join(",", row.AttachmentFileIds ?? []) };

    /// <summary>实质性改稿后撤销原审批和预约。</summary>
    public static void Revise(Notice row)
    {
        row.ContentVersion++;
        row.Status = "DRAFT";
        row.ApprovedBy = null;
        row.ApprovedByName = "";
        row.ApprovedAt = row.ScheduledAt = null;
    }

    /// <summary>校验当前状态后执行审批、预约、取消预约或撤回。</summary>
    public static void Transition(Notice row, string action, User user, DateTime now, DateTime? scheduledAt = null)
    {
        if (!Actions(row, _ => true, _ => false).Contains(action)) throw new Fault(ErrorCodes.NoticeStateInvalid);
        switch (action)
        {
            case "approve":
                row.Status = "APPROVED";
                row.ApprovedBy = user.Id;
                row.ApprovedByName = user.RealName;
                row.ApprovedAt = now;
                break;
            case "schedule":
                if (scheduledAt == null || scheduledAt <= now) throw new Fault(ErrorCodes.NoticeScheduleInvalid);
                row.Status = "SCHEDULED";
                row.ScheduledAt = scheduledAt;
                break;
            case "cancelSchedule":
                row.Status = row.PublishMode == "APPROVAL" ? "APPROVED" : "DRAFT";
                row.ScheduledAt = null;
                break;
            case "withdraw":
                row.Status = "WITHDRAWN";
                break;
            default: throw new Fault(ErrorCodes.NoticeStateInvalid);
        }
    }

    /// <summary>仅对指定用户且要求回执的公告固定应回执人数。</summary>
    public static void Publish(Notice row, int count, DateTime now)
    {
        if (row.Status != "SCHEDULED" && !Actions(row, _ => true, _ => false).Contains("publish"))
            throw new Fault(ErrorCodes.NoticeStateInvalid);
        if (count <= 0) throw new Fault(ErrorCodes.NoticeAudienceEmpty);
        row.Status = "PUBLISHED";
        row.PublishedAt = now;
        if ((row.AudienceType == "USER" || row.RecipientSnapshot != null) && row.ReceiptMode != "NONE") row.ExpectedReceiptCount = count;
    }

    /// <summary>校验发布权限、时间和停机补发策略。</summary>
    public static bool CanDispatch(Notice row, bool authorized, DateTime now, bool catchUp = false) =>
        row.Status == "SCHEDULED" && authorized && (catchUp || row.ScheduledAt >= now.AddMinutes(-5)) && row.ScheduledAt <= now;

    /// <summary>预约无法兑现时转为待重新确认。</summary>
    public static void Reconfirm(Notice row)
    {
        if (row.Status != "SCHEDULED") throw new Fault(ErrorCodes.NoticeStateInvalid);
        row.Status = "RECONFIRM";
    }
}

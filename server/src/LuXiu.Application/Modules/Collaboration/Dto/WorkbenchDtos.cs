namespace LuXiu.Application;

/// <summary>工作台当前用户身份。</summary>
/// <param name="UserId">用户标识。</param>
/// <param name="RealName">真实姓名。</param>
/// <param name="OrgName">组织名称。</param>
/// <param name="TenantName">租户名称。</param>
/// <param name="IsSuperAdmin">是否为系统超管。</param>
public record WorkIdentity(long UserId, string RealName, string OrgName, string TenantName, bool IsSuperAdmin);

/// <summary>快捷入口及其导航地址。</summary>
/// <param name="Code">业务编码。</param>
/// <param name="Title">标题。</param>
/// <param name="TitleKey">标题的本地化键。</param>
/// <param name="Icon">菜单图标。</param>
/// <param name="RoutePath">前端路由路径。</param>
public record Shortcut(string Code, string Title, string TitleKey, string Icon, string RoutePath);

/// <summary>按业务类型汇总的待办。</summary>
/// <param name="BusinessType">业务类型。</param>
/// <param name="Count">数量。</param>
/// <param name="TargetPath">业务跳转路径。</param>
public record TodoGroup(string BusinessType, int Count, string TargetPath);

/// <summary>当前用户待办总数与分组。</summary>
/// <param name="Total">符合条件的总数。</param>
/// <param name="Groups">分组统计。</param>
public record PendingSummary(int Total, List<TodoGroup> Groups);

/// <summary>可跳转的待办事项。</summary>
/// <param name="Id">唯一标识，接口以十进制字符串传输。</param>
/// <param name="BusinessType">业务类型。</param>
/// <param name="BusinessId">业务记录标识。</param>
/// <param name="BusinessVersion">触发通知的业务版本。</param>
/// <param name="Title">标题。</param>
/// <param name="StepLabel">当前办理环节。</param>
/// <param name="InitiatorName">发起人姓名。</param>
/// <param name="UpdatedAt">最近更新时间。</param>
/// <param name="ActionLabel">操作按钮文本。</param>
/// <param name="TargetPath">业务跳转路径。</param>
public record TodoItem(string Id, string BusinessType, long BusinessId, int BusinessVersion, string Title,
    string StepLabel, string InitiatorName, DateTime UpdatedAt, string ActionLabel, string TargetPath);

/// <summary>完整待办统计与首页展示明细。</summary>
/// <param name="Total">符合条件的总数。</param>
/// <param name="Groups">分组统计。</param>
/// <param name="Items">当前结果列表。</param>
public record Todos(int Total, List<TodoGroup> Groups, List<TodoItem> Items);

/// <summary>工作台提醒。</summary>
/// <param name="Id">唯一标识，接口以十进制字符串传输。</param>
/// <param name="BusinessType">业务类型。</param>
/// <param name="Title">标题。</param>
/// <param name="OccurredAt">发生时间。</param>
/// <param name="TargetPath">业务跳转路径。</param>
/// <param name="Read">是否已读。</param>
public record Alert(long Id, string BusinessType, string Title, DateTime OccurredAt, string TargetPath, bool Read);

/// <summary>近期公告及本人回执状态。</summary>
/// <param name="Id">唯一标识，接口以十进制字符串传输。</param>
/// <param name="Title">标题。</param>
/// <param name="NoticeType">公告类型。</param>
/// <param name="Priority">公告优先级。</param>
/// <param name="PublishedAt">发布时间。</param>
/// <param name="ReceiptMode">回执方式。</param>
/// <param name="Confirmed">本人是否已确认。</param>
/// <param name="ConfirmedAt">回执确认时间。</param>
public record RecentNotice(long Id, string Title, string NoticeType, string Priority, DateTime? PublishedAt,
    string ReceiptMode, bool Confirmed, DateTime? ConfirmedAt);

/// <summary>当前用户的工作台汇总。</summary>
/// <param name="Identity">当前用户身份。</param>
/// <param name="Shortcuts">快捷入口。</param>
/// <param name="Todos">待办事项及其统计。</param>
/// <param name="TenantExpiry">租户到期统计。</param>
/// <param name="Alerts">工作台提醒。</param>
/// <param name="RecentNotices">近期公告。</param>
public record WorkSummary(WorkIdentity Identity, List<Shortcut> Shortcuts, Todos Todos,
    ExpirySummary? TenantExpiry, List<Alert> Alerts, List<RecentNotice> RecentNotices)
{
    /// <summary>个人未读消息分类统计。</summary>
    public required UnreadSummary Unread { get; init; }
    /// <summary>按当前授权及数据范围汇总。</summary>
    public required WorkStatistics Statistics { get; init; }
    /// <summary>当前租户近七个上海自然日的审计统计，日期升序，无权限时为空。</summary>
    public List<WorkActivityDay>? ActivityTrend { get; init; }
    /// <summary>当前租户近七个上海自然日的任务执行结果，无运维查看权限时为空。</summary>
    public WorkTaskHealth? TaskHealth { get; init; }
    /// <summary>企业套餐与账号使用情况，宿主域、未绑定套餐或无权查看全部账号时为空。</summary>
    public WorkTenantPackage? TenantPackage { get; init; }
    /// <summary>本人可查询的常用报表，最多六份，无报表查看权限时为空。</summary>
    public List<QuickReport>? QuickReports { get; init; }
}

/// <summary>工作台指标，无权项为空。</summary>
public record WorkStatistics(int? Tenants, int? Orgs, int? Users, int? EnabledUsers, int? Roles, int? Positions)
{
    /// <summary>当前租户有效在线会话数，同一账号的多个终端分别计数。</summary>
    public int? OnlineSessions { get; init; }
}

/// <summary>单个自然日的审计记录数，无记录时补零。</summary>
/// <param name="Date">日期，格式为 yyyy-MM-dd。</param>
/// <param name="Logins">登录类审计记录数。</param>
/// <param name="Operations">操作类审计记录数。</param>
public record WorkActivityDay(DateOnly Date, int Logins, int Operations);

/// <summary>按开始时间统计实际执行的定时任务，不含抢锁跳过的记录。</summary>
/// <param name="Total">执行总次数。</param>
/// <param name="Succeeded">成功次数。</param>
/// <param name="Failed">失败次数。</param>
/// <param name="SuccessRate">成功率百分比，保留两位小数，无执行记录时为空。</param>
public record WorkTaskHealth(int Total, int Succeeded, int Failed, decimal? SuccessRate);

/// <summary>当前企业绑定的功能套餐及账号统计。</summary>
/// <param name="PackageName">套餐名称。</param>
/// <param name="ExpiresAt">企业租户到期时间，未设到期日时为空。</param>
/// <param name="DaysRemaining">按上海自然日计算的剩余天数，未设到期日时为空。</param>
/// <param name="EnabledUsers">启用账号数。</param>
/// <param name="TotalUsers">账号总数。</param>
public record WorkTenantPackage(string PackageName, DateTime? ExpiresAt, int? DaysRemaining, int EnabledUsers, int TotalUsers);

/// <summary>可直接进入的报表。</summary>
/// <param name="Id">报表标识，以十进制字符串传输。</param>
/// <param name="Code">报表编码。</param>
/// <param name="Name">报表名称。</param>
/// <param name="Description">所绑定数据集的说明。</param>
public record QuickReport(long Id, string Code, string Name, string Description);

/// <summary>按展示顺序保存的快捷菜单。</summary>
/// <param name="MenuCodes">按展示顺序排列的菜单编码。</param>
public record ShortcutInput(string[] MenuCodes);

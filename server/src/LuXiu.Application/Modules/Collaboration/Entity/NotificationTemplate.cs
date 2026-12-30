namespace LuXiu.Application;

/// <summary>按租户、业务、渠道和语种维护的通知模板覆写。</summary>
[SugarTable("sys_notification_template")]
[SugarIndex("uq_notification_template", nameof(TenantId), OrderByType.Asc, nameof(BusinessType), OrderByType.Asc,
    nameof(Channel), OrderByType.Asc, nameof(Language), OrderByType.Asc, true)]
public sealed class NotificationTemplate : BaselineEntry
{
    /// <inheritdoc/>
    public override object SettingKey() => (BusinessType, Channel, Language);

    /// <summary>业务事件。</summary>
    [SugarColumn(ColumnName = "business_type", Length = 64)] public string BusinessType { get; set; } = "";
    /// <summary>站内或邮件渠道。</summary>
    [SugarColumn(ColumnName = "channel", Length = 16)] public string Channel { get; set; } = "";
    /// <summary>语种代码。</summary>
    [SugarColumn(ColumnName = "language", Length = 32)] public string Language { get; set; } = "";
    /// <summary>通知标题模板。</summary>
    [SugarColumn(ColumnName = "title_template", Length = 200)] public string TitleTemplate { get; set; } = "";
    /// <summary>通知正文模板。</summary>
    [SugarColumn(ColumnName = "body_template", Length = 2000)] public string BodyTemplate { get; set; } = "";
    /// <summary>停用时按内置模板发送。</summary>
    [SugarColumn(ColumnName = "enabled", DefaultValue = "1")] public bool Enabled { get; set; }
    /// <summary>维护说明。</summary>
    [SugarColumn(ColumnName = "remark", Length = 255)] public string Remark { get; set; } = "";
}

using System.ComponentModel.DataAnnotations;

namespace LuXiu.Application;

/// <summary>保存租户通知模板，首次保存使用版本零。</summary>
public record NotificationTemplateInput(string BusinessType, string Channel, string Language, string TitleTemplate,
    string BodyTemplate, [Required] bool? Enabled = null, string? Remark = null, int Version = 0);

/// <summary>试算模板，不保存或发信。</summary>
public record NotificationPreviewInput(string BusinessType, string Channel, string Language, string TitleTemplate,
    string BodyTemplate, Dictionary<string, string>? Variables = null);

/// <summary>变量名称及说明。</summary>
public record TemplateVariable(string Name, string Description);

/// <summary>内置和自定义通知模板的合并视图。</summary>
public record NotificationTemplateView(string BusinessType, string Channel, string Language, string TitleTemplate,
    string BodyTemplate, bool Enabled, string Remark, int Version, bool Customized, TemplateVariable[] Variables,
    string DefaultTitleTemplate, string DefaultBodyTemplate)
{
    /// <summary>模板标识，仅已配置的模板具有标识。</summary>
    public long? Id { get; init; }
    /// <summary>是否存在企业覆盖。</summary>
    public bool IsOverridden { get; init; }
    /// <summary>能否恢复全局值。</summary>
    public bool CanReset => IsOverridden;
}

/// <summary>预览与实际投递使用同一份渲染结果。</summary>
/// <param name="Title">纯文本标题。</param>
/// <param name="Body">站内消息为纯文本。邮件为单次转义的 HTML 片段，只有换行生成的 br 标签，按 HTML 安全渲染。</param>
public record RenderedNotification(string Title, string Body);

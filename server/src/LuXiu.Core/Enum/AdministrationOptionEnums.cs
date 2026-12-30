namespace LuXiu.Core;

/// <summary>菜单适用范围。</summary>
[DictEnum("menu_scope")]
public enum MenuScopeEnum
{
    /// <summary>通用。</summary>
    [Option("COMMON", "通用", "Common", "")] Common,
    /// <summary>平台。</summary>
    [Option("PLATFORM", "平台", "Platform", "")] Platform,
}

/// <summary>菜单类型。</summary>
[DictEnum("menu_type")]
public enum MenuTypeEnum
{
    /// <summary>目录。</summary>
    [Option("GROUP", "目录", "Folder", "")] Group,
    /// <summary>页面。</summary>
    [Option("ROUTE", "页面", "Page", "")] Route,
    /// <summary>按钮。</summary>
    [Option("BUTTON", "按钮", "Button", "")] Button,
    /// <summary>外链。</summary>
    [Option("EXTERNAL", "外链", "External link", "")] External,
    /// <summary>报表。</summary>
    [Option("REPORT", "报表", "Report", "")] Report,
}

/// <summary>菜单打开方式。</summary>
[DictEnum("menu_open_mode")]
public enum MenuOpenModeEnum
{
    /// <summary>在新标签页打开。</summary>
    [Option("NEW_WINDOW", "在新标签页打开", "Open in a new tab", "")] NewWindow,
    /// <summary>内嵌显示。</summary>
    [Option("EMBED", "内嵌显示", "Embed in workspace", "")] Embed,
}

/// <summary>字典标签样式。</summary>
[DictEnum("dict_tag_type")]
public enum DictTagTypeEnum
{
    /// <summary>常规。</summary>
    [Option("default", "常规", "Neutral", "")] Default,
    /// <summary>主题。</summary>
    [Option("primary", "主题", "Primary", "")] Primary,
    /// <summary>成功。</summary>
    [Option("success", "成功", "Success", "")] Success,
    /// <summary>警告。</summary>
    [Option("warning", "警告", "Warning", "")] Warning,
    /// <summary>危险。</summary>
    [Option("danger", "危险", "Danger", "")] Danger,
    /// <summary>信息。</summary>
    [Option("info", "信息", "Info", "")] Info,
}

/// <summary>企业到期筛选。</summary>
[DictEnum("tenant_expiry_bucket")]
public enum TenantExpiryBucketEnum
{
    /// <summary>7 天内到期。</summary>
    [Option("EXPIRING_7D", "7 天内到期", "Expires within 7 days", "")] Expiring7Days,
    /// <summary>30 天内到期。</summary>
    [Option("EXPIRING_30D", "30 天内到期", "Expires within 30 days", "")] Expiring30Days,
    /// <summary>已过期。</summary>
    [Option("EXPIRED", "已过期", "Expired", "")] Expired,
    /// <summary>今日调整到期日。</summary>
    [Option("UPDATED_TODAY", "今日调整到期日", "Expiry updated today", "")] UpdatedToday,
}

/// <summary>语言书写方向。</summary>
[DictEnum("language_direction")]
public enum LanguageDirectionEnum
{
    /// <summary>从左到右。</summary>
    [Option("LTR", "从左到右", "Left to right", "")] LeftToRight,
    /// <summary>从右到左。</summary>
    [Option("RTL", "从右到左", "Right to left", "")] RightToLeft,
}

/// <summary>参数值类型。</summary>
[DictEnum("parameter_value_type")]
public enum ParameterValueTypeEnum
{
    /// <summary>文本。</summary>
    [Option("STRING", "文本", "Text", "")] Text,
    /// <summary>数值。</summary>
    [Option("NUMBER", "数值", "Number", "")] Number,
    /// <summary>布尔值。</summary>
    [Option("BOOLEAN", "布尔值", "Boolean", "")] Boolean,
    /// <summary>JSON 文档。</summary>
    [Option("JSON", "JSON 文档", "JSON document", "")] Json,
}

/// <summary>外部认证源类型。</summary>
[DictEnum("auth_provider_type")]
public enum AuthProviderTypeEnum
{
    /// <summary>域账号（LDAP）。</summary>
    [Option("LDAP", "域账号（LDAP）", "Directory (LDAP)", "")] Ldap,
    /// <summary>企业微信。</summary>
    [Option("WECOM", "企业微信", "WeCom", "")] WeCom,
    /// <summary>钉钉。</summary>
    [Option("DINGTALK", "钉钉", "DingTalk", "")] DingTalk,
    /// <summary>飞书。</summary>
    [Option("FEISHU", "飞书", "Feishu", "")] Feishu,
    /// <summary>开放身份认证（OIDC）。</summary>
    [Option("OIDC", "开放身份认证（OIDC）", "OpenID Connect", "")] Oidc,
}

/// <summary>翻译对象。</summary>
[DictEnum("translation_target")]
public enum TranslationTargetEnum
{
    /// <summary>菜单标题。</summary>
    [Option("SysMenu", "菜单标题", "Menu title", "")] Menu,
    /// <summary>字典类型名称。</summary>
    [Option("SysDictType", "字典类型名称", "Dictionary type name", "")] DictType,
    /// <summary>字典项标签。</summary>
    [Option("SysDictData", "字典项标签", "Dictionary item label", "")] DictItem,
    /// <summary>错误提示译文。</summary>
    [Option("SysErrorCode", "错误提示译文", "Error message", "")] ErrorCode,
    /// <summary>其他自定义实体。</summary>
    [Option("custom", "其他自定义实体", "Other custom entity", "")] Custom,
}

/// <summary>行政区划层级。</summary>
[DictEnum("region_level")]
public enum RegionLevelEnum
{
    /// <summary>省级。</summary>
    [Option("1", "省级", "Province", "")] Province,
    /// <summary>市级。</summary>
    [Option("2", "市级", "City", "")] City,
    /// <summary>区县。</summary>
    [Option("3", "区县", "District / county", "")] District,
    /// <summary>乡镇/街道。</summary>
    [Option("4", "乡镇/街道", "Township / subdistrict", "")] Township,
}

/// <summary>行政区划同步层级。</summary>
[DictEnum("region_sync_level")]
public enum RegionSyncLevelEnum
{
    /// <summary>四级 · 省 / 市 / 区县 / 乡镇或街道。</summary>
    [Option("4", "四级 · 省 / 市 / 区县 / 乡镇或街道", "4 levels · Through townships and subdistricts", "")] Township,
    /// <summary>三级 · 省 / 市 / 区县。</summary>
    [Option("3", "三级 · 省 / 市 / 区县", "3 levels · Through districts and counties", "")] District,
}

/// <summary>行政区划同步范围。</summary>
[DictEnum("region_sync_scope")]
public enum RegionSyncScopeEnum
{
    /// <summary>全国全量。</summary>
    [Option("false", "全国全量", "Nationwide", "")] Nationwide,
    /// <summary>指定省份。</summary>
    [Option("true", "指定省份", "Selected provinces", "")] SelectedProvinces,
}

/// <summary>批量导入模式。</summary>
[DictEnum("import_mode")]
public enum ImportModeEnum
{
    /// <summary>仅新增。</summary>
    [Option("CREATE_ONLY", "仅新增", "Create only", "")] CreateOnly,
    /// <summary>新增并更新。</summary>
    [Option("UPSERT", "新增并更新", "Create and update", "")] Upsert,
}

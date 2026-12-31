using System.Text.Json.Serialization;

namespace LuXiu.Application;

/// <summary>参与人沟通记录，独立于审批意见，不改变办理版本。</summary>
[SugarTable("oa_process_comment")]
[SugarIndex("ix_oa_comment_instance", nameof(TenantId), OrderByType.Asc, nameof(InstanceId), OrderByType.Asc, nameof(Id), OrderByType.Asc, false)]
public sealed class OaComment : EntityBaseTenant
{
    /// <summary>关联审批单。</summary>
    [SugarColumn(ColumnName = "instance_id")]
    public long InstanceId { get; set; }
    /// <summary>纯文本评论。</summary>
    [SugarColumn(ColumnName = "content", Length = 2000)]
    public string Content { get; set; } = "";
    /// <summary>提醒参与人快照。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "mentions_json", ColumnDataType = "text")]
    public string MentionsJson { get; set; } = "";
    /// <summary>被提醒的参与人。</summary>
    [SugarColumn(IsIgnore = true)]
    public OaPerson[] Mentions => OaFlowService.Read<OaPerson[]>(MentionsJson);
}

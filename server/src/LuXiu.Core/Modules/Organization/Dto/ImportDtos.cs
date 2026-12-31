using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

/// <summary>导入文件各类行数统计。</summary>
/// <param name="Total">符合条件的总数。</param>
/// <param name="CreateCount">预计新增行数。</param>
/// <param name="UpdateCount">预计更新行数。</param>
/// <param name="UnchangedCount">无变化行数。</param>
/// <param name="ErrorCount">异常行数。</param>
public record ImportSummary(int Total, int CreateCount, int UpdateCount, int UnchangedCount, int ErrorCount);

/// <summary>导入行的解析与校验结果。</summary>
/// <param name="RowNo">文件行号。</param>
/// <param name="Action">操作类型。</param>
/// <param name="Valid">是否校验通过。</param>
/// <param name="Reason">校验结果说明。</param>
/// <param name="Data">业务数据。</param>
public record ImportRow(int RowNo, string Action, bool Valid, string Reason, Dictionary<string, string> Data);

/// <summary>导入预览结果和一次性提交标识。</summary>
/// <param name="ImportToken">一次性导入标识。</param>
/// <param name="Kind">导入类型。</param>
/// <param name="Summary">汇总信息。</param>
/// <param name="Rows">结果行列表。</param>
public record ImportPreview(string ImportToken, string Kind, ImportSummary Summary, List<ImportRow> Rows);

/// <summary>新建账号一次性返回的初始密码。</summary>
/// <param name="Account">登录账号。</param>
/// <param name="InitialPassword">初始密码，自动生成时仅返回一次。</param>
public record InitialPasswordItem(string Account, string InitialPassword);

/// <summary>已提交的导入结果和新账号初始密码。</summary>
/// <param name="CreatedCount">实际新增行数。</param>
/// <param name="UpdatedCount">实际更新数量。</param>
/// <param name="SkippedCount">跳过行数。</param>
/// <param name="FailedRows">失败行明细。</param>
/// <param name="InitialPasswords">新建账号的一次性初始密码列表。</param>
public record ImportResult(int CreatedCount, int UpdatedCount, int SkippedCount, List<ImportRow> FailedRows,
    List<InitialPasswordItem> InitialPasswords)
{
    /// <summary>交付策略。</summary>
    public string? DeliveryMode { get; init; }
    /// <summary>未能投递邮件的账号，管理员可重置。</summary>
    public string[] DeliveryFailures { get; init; } = [];
}

/// <summary>一次性导入提交请求。</summary>
/// <param name="ImportToken">一次性导入标识。</param>
/// <param name="SkipErrors">是否跳过异常行。</param>
/// <param name="Mode">必须与预检模式一致。</param>
public record ImportCommit(string ImportToken, [Required] bool? SkipErrors, [Required] string? Mode);

/// <summary>查询错误回执不消费预检令牌。</summary>
public record ImportReceipt(string ImportToken);

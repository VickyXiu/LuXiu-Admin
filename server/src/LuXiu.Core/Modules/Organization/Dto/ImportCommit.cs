using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

/// <summary>一次性导入提交请求。</summary>
/// <param name="ImportToken">一次性导入标识。</param>
/// <param name="SkipErrors">是否跳过异常行。</param>
/// <param name="Mode">必须与预检模式一致。</param>
public record ImportCommit(string ImportToken, [Required] bool? SkipErrors, [Required] string? Mode);

/// <summary>查询错误回执不消费预检令牌。</summary>
public record ImportReceipt(string ImportToken);

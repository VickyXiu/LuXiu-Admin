using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

/// <summary>表单定义与结构描述。</summary>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="SchemaJson">表单结构的JSON字符串。</param>
/// <param name="Status">状态。</param>
/// <param name="Version">乐观锁版本号。</param>
public record FormInput(string Code, string Name, string SchemaJson, [Required] int? Status = null, int? Version = null);

namespace LuXiu.Core;

/// <summary>按标识、编码和名称选择的候选项。</summary>
/// <param name="Id">唯一标识，接口以十进制字符串传输。</param>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
public record Option(long Id, string Code, string Name);

namespace LuXiu.Core;

/// <summary>重置后一次性返回的临时密码。</summary>
/// <param name="TemporaryPassword">一次性临时密码。</param>
public record Temporary(string? TemporaryPassword)
{
    /// <summary>本次初始密码的交付状态。</summary>
    public string? Delivery { get; init; }
}

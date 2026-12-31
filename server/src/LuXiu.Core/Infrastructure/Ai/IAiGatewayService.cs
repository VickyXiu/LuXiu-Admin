using Microsoft.Extensions.AI;

namespace LuXiu.Core;

/// <summary>统一对话入口，供业务模块按需使用已注册的模型客户端。</summary>
public interface IAiGatewayService
{
    /// <summary>已启用且存在模型客户端。</summary>
    bool IsAvailable { get; }

    /// <summary>功能关闭或缺少客户端时返回 null，模型调用错误和取消由调用方处理。</summary>
    Task<ChatResponse?> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        CancellationToken cancellationToken = default);
}

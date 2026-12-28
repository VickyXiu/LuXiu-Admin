/// <summary>统一错误响应，包含可本地化的语义错误码和追踪标识。</summary>
/// <param name="Code">语义错误码。</param>
/// <param name="Message">响应消息。</param>
/// <param name="Details">错误详情与本地化参数。</param>
/// <param name="TraceId">用于日志联查的请求追踪标识。</param>
public record ErrorBody(string Code, string Message, object Details, string TraceId);

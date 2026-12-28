namespace LuXiu.Core;

/// <summary>错误消息本地化接口。</summary>
public interface IErrorMessageLocalizer
{
    /// <summary>按错误码、语种和详情生成消息。</summary>
    string Localize(string code, string language, IReadOnlyDictionary<string, object> details);
}

/// <summary>指定签名端点需要的开放范围。</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class OpenScopeAttribute(string code) : Attribute
{
    /// <summary>应用授权范围编码。</summary>
    public string Code => code;
}

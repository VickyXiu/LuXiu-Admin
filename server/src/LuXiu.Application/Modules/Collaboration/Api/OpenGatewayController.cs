namespace LuXiu.Application;

/// <summary>面向已授权业务应用的签名网关。</summary>
[Route("api/v1/open")]
public sealed class OpenGatewayController(NoticeService notices) : Api
{
    /// <summary>以应用身份创建公告草稿，审批和发布沿用租户流程。</summary>
    [HttpPost("notices"), OpenScope("notices.write")]
    public Result<Notice> Create(NoticeInput input) => Send(notices.Save(null, input));
}

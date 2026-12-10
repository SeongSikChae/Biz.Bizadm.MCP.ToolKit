namespace Biz.Bizadm.MCP.ToolKit.Ftp;

/// <summary>서버가 거부·실패 응답을 준 실패</summary>
/// <param name="code">서버 응답 코드</param>
/// <param name="replyMessage">서버 응답 문구</param>
internal sealed class FtpReplyException(string code, string replyMessage) : Exception($"{code} {replyMessage}")
{
    /// <summary>서버 응답 코드</summary>
    public string Code { get; } = code;

    /// <summary>서버 응답 문구</summary>
    public string ReplyMessage { get; } = replyMessage;
}

namespace Biz.Bizadm.MCP.ToolKit.Ftp;

/// <summary>FTP 서버에 접속해 세션을 만든다.</summary>
internal interface IFtpSessionFactory
{
    /// <summary>인스턴스의 서버에 접속하고 로그인한 뒤의 기본 폴더를 읽은 세션을 돌려준다. 실패하면 접속을 정리하고 예외를 올린다.</summary>
    Task<IFtpSession> ConnectAsync(FtpInstance instance, CancellationToken cancellationToken);
}

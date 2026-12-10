namespace Biz.Bizadm.MCP.ToolKit.Ftp;

/// <summary>평문 FTP 서버 한 대의 접속 정보</summary>
public sealed class FtpInstance
{
    /// <summary>인스턴스 이름. Tool의 <c>instance</c> 인자 값이며 대소문자를 구분하지 않는다.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>FTP 서버 호스트 이름 또는 IP 주소</summary>
    public string Host { get; set; } = string.Empty;

    /// <summary>접속 포트(선택, 1~65535). 생략하면 21번이다.</summary>
    public int? Port { get; set; }

    /// <summary>로그인 사용자. 익명 로그인은 없다.</summary>
    public string User { get; set; } = string.Empty;

    /// <summary>로그인 비밀번호</summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>원격 경로와 목록 이름의 인코딩(선택). 생략하면 서버 FEAT에 UTF8이 있으면 UTF-8, 없으면 ASCII를 쓴다.</summary>
    public FtpNameEncoding? NameEncoding { get; set; }

    /// <summary>용도 설명(선택). <c>ftp_list_instances</c>에 노출된다.</summary>
    public string? Description { get; set; }
}

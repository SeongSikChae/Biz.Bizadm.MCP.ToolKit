namespace Biz.Bizadm.MCP.ToolKit.Ftp;

/// <summary>FTP Tool 옵션</summary>
public sealed class FtpOptions
{
    /// <summary>등록할 FTP 인스턴스 목록. 1개 이상이어야 하며 기본 인스턴스는 없다.</summary>
    public IList<FtpInstance> Instances { get; set; } = [];
}

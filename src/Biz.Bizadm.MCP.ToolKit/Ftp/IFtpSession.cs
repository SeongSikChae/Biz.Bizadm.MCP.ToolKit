using System.Text;

using FluentFTP;

namespace Biz.Bizadm.MCP.ToolKit.Ftp;

/// <summary>접속한 FTP 서버 하나에 대한 명령. 서버가 거부 응답을 준 실패는 <see cref="FtpReplyException"/>이다.</summary>
internal interface IFtpSession : IAsyncDisposable
{
    /// <summary>이 접속에서 쓰는 인코딩</summary>
    Encoding Encoding { get; }

    /// <summary>로그인한 뒤의 기본 폴더(접속 직후 한 번 읽은 값)</summary>
    string WorkingDirectory { get; }

    /// <summary>마지막 서버 응답</summary>
    (string Code, string Message) LastReply { get; }

    /// <summary>폴더가 있는지 확인한다. 없으면 <see cref="LastReply"/>에 그 응답이 남는다.</summary>
    Task<bool> DirectoryExistsAsync(string path, CancellationToken cancellationToken);

    /// <summary>파일이 있는지 확인한다.</summary>
    Task<bool> FileExistsAsync(string path, CancellationToken cancellationToken);

    /// <summary>폴더의 항목을 서버가 준 순서대로 돌려준다.</summary>
    Task<IReadOnlyList<FtpListItem>> ListAsync(string path, CancellationToken cancellationToken);

    /// <summary>파일 내용을 <paramref name="destination"/>에 쓴다.</summary>
    Task DownloadAsync(string path, Stream destination, CancellationToken cancellationToken);

    /// <summary><paramref name="source"/>의 내용을 올린다.</summary>
    Task UploadAsync(Stream source, string path, CancellationToken cancellationToken);

    /// <summary>파일 이름을 바꾼다. 대상을 미리 지우거나 확인하지 않는다.</summary>
    Task RenameAsync(string from, string to, CancellationToken cancellationToken);

    /// <summary>파일을 지운다.</summary>
    Task DeleteFileAsync(string path, CancellationToken cancellationToken);
}

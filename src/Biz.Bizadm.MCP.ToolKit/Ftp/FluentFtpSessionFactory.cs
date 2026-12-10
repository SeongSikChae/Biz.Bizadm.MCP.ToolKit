using System.Text;

using FluentFTP;
using FluentFTP.Exceptions;

namespace Biz.Bizadm.MCP.ToolKit.Ftp;

/// <summary>FluentFTP <see cref="AsyncFtpClient"/>로 평문 FTP 서버에 접속한다.</summary>
internal sealed class FluentFtpSessionFactory : IFtpSessionFactory
{
    private const int DefaultPort = 21;

    /// <summary>인스턴스 값으로 클라이언트를 만든다(접속하지 않는다).</summary>
    internal static AsyncFtpClient CreateClient(FtpInstance instance)
    {
        FtpConfig config = new() { SanitizeTraversal = false };
        AsyncFtpClient client = new(instance.Host, instance.User, instance.Password, instance.Port ?? DefaultPort, config);
        switch (instance.NameEncoding)
        {
            case FtpNameEncoding.Utf8:
                client.Encoding = new UTF8Encoding(false);
                break;
            case FtpNameEncoding.Cp949:
                // 프로세스 전역 등록 없이 코드 페이지 제공자에서 직접 얻는다
                client.Encoding = CodePagesEncodingProvider.Instance.GetEncoding(949)!;
                break;
        }
        return client;
    }

    /// <inheritdoc />
    public async Task<IFtpSession> ConnectAsync(FtpInstance instance, CancellationToken cancellationToken)
    {
        AsyncFtpClient client = CreateClient(instance);
        try
        {
            await client.Connect(cancellationToken).ConfigureAwait(false);
            string workingDirectory = await client.GetWorkingDirectory(cancellationToken).ConfigureAwait(false);
            return new FluentFtpSession(client, workingDirectory);
        }
        catch (Exception ex)
        {
            await client.DisposeAsync().ConfigureAwait(false);
            throw FluentFtpSession.Translate(ex);
        }
    }
}

/// <summary>접속을 연 <see cref="AsyncFtpClient"/> 하나를 <see cref="IFtpSession"/>으로 감싼다.</summary>
internal sealed class FluentFtpSession(AsyncFtpClient client, string workingDirectory) : IFtpSession
{
    /// <inheritdoc />
    public Encoding Encoding => client.Encoding;

    /// <inheritdoc />
    public string WorkingDirectory { get; } = workingDirectory;

    /// <inheritdoc />
    public (string Code, string Message) LastReply => (client.LastReply.Code, client.LastReply.Message);

    /// <inheritdoc />
    public async Task<bool> DirectoryExistsAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            return await client.DirectoryExists(path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ShouldTranslate(ex))
        {
            throw Translate(ex);
        }
    }

    /// <inheritdoc />
    public async Task<bool> FileExistsAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            return await client.FileExists(path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ShouldTranslate(ex))
        {
            throw Translate(ex);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<FtpListItem>> ListAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            FtpListItem[] items = await client.GetListing(path, cancellationToken).ConfigureAwait(false);
            // LIST를 거부해도 라이브러리는 예외 없이 빈 목록을 주고 거부 응답만 남긴다
            if (!client.LastReply.Success)
                throw new FtpReplyException(client.LastReply.Code, client.LastReply.Message);
            return items;
        }
        catch (Exception ex) when (ShouldTranslate(ex))
        {
            throw Translate(ex);
        }
    }

    /// <inheritdoc />
    public async Task DownloadAsync(string path, Stream destination, CancellationToken cancellationToken)
    {
        try
        {
            // DownloadBytes는 전송이 끊겨도 받은 일부를 오류 없이 주므로 쓰지 않는다
            bool ok = await client.DownloadStream(destination, path, token: cancellationToken).ConfigureAwait(false);
            if (!ok)
                throw new FtpReplyException(client.LastReply.Code, client.LastReply.Message);
        }
        catch (Exception ex) when (ShouldTranslate(ex))
        {
            throw Translate(ex);
        }
    }

    /// <inheritdoc />
    public async Task UploadAsync(Stream source, string path, CancellationToken cancellationToken)
    {
        try
        {
            // 임시 이름은 호출마다 새 GUID라 서버에 미리 있는지 확인하지 않는다
            FtpStatus status = await client.UploadStream(source, path, FtpRemoteExists.NoCheck, createRemoteDir: false, token: cancellationToken).ConfigureAwait(false);
            if (status == FtpStatus.Failed)
                throw new FtpReplyException(client.LastReply.Code, client.LastReply.Message);
        }
        catch (Exception ex) when (ShouldTranslate(ex))
        {
            throw Translate(ex);
        }
    }

    /// <inheritdoc />
    public async Task RenameAsync(string from, string to, CancellationToken cancellationToken)
    {
        try
        {
            await client.Rename(from, to, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ShouldTranslate(ex))
        {
            throw Translate(ex);
        }
    }

    /// <inheritdoc />
    public async Task DeleteFileAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            await client.DeleteFile(path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ShouldTranslate(ex))
        {
            throw Translate(ex);
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() => client.DisposeAsync();

    /// <summary>예외 사슬에 서버 응답 거부(<see cref="FtpCommandException"/>)가 있으면 <see cref="FtpReplyException"/>으로 바꾸고, 없으면 받은 예외를 그대로 돌려준다.</summary>
    internal static Exception Translate(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is FtpCommandException command)
                return new FtpReplyException(command.CompletionCode, ReplyText(command));
        }
        return exception;
    }

    // 라이브러리는 예외 메시지를 "Code: <코드> Message: <응답 문구>"로 만들므로 앞 머리를 떼고 응답 문구만 꺼낸다.
    private static string ReplyText(FtpCommandException command)
    {
        string prefix = $"Code: {command.CompletionCode} Message: ";
        return command.Message.StartsWith(prefix, StringComparison.Ordinal) ? command.Message[prefix.Length..] : command.Message;
    }

    private static bool ShouldTranslate(Exception exception) => exception is not (OperationCanceledException or FtpReplyException);
}

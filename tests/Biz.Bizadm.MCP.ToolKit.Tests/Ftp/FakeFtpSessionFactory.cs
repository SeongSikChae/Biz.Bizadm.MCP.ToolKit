using System.Text;

using Biz.Bizadm.MCP.ToolKit.Ftp;
using Biz.Bizadm.MCP.ToolKit.Tools.Ftp;
using FluentFTP;

namespace Biz.Bizadm.MCP.ToolKit.Tests.Ftp;

/// <summary>메모리의 파일·폴더로 동작하고 받은 호출을 기록하는 FTP 세션 팩터리. 시험마다 새로 만들어 쓴다.</summary>
internal sealed class FakeFtpSessionFactory : IFtpSessionFactory
{
    /// <summary>원격 파일(경로 → 바이트). 경로는 받은 문자열 그대로 키로 쓴다.</summary>
    public Dictionary<string, byte[]> Files { get; } = [];

    /// <summary>원격 폴더 집합</summary>
    public HashSet<string> Directories { get; } = ["/"];

    /// <summary>로그인한 뒤의 기본 폴더</summary>
    public string WorkingDirectory { get; set; } = "/";

    /// <summary>접속에서 쓰는 인코딩</summary>
    public Encoding Encoding { get; set; } = new UTF8Encoding(false);

    /// <summary>설정하면 접속이 이 예외로 실패한다.</summary>
    public Exception? ConnectFailure { get; set; }

    /// <summary>폴더가 없을 때 <see cref="IFtpSession.LastReply"/>에 남는 응답</summary>
    public (string Code, string Message) MissingDirectoryReply { get; set; } = ("550", "No such directory");

    /// <summary><see cref="IFtpSession.ListAsync"/>가 줄 항목</summary>
    public IReadOnlyList<FtpListItem> ListItems { get; set; } = [];

    /// <summary>이름 바꾸기가 같은 이름의 대상 파일을 덮어쓰는지</summary>
    public bool RenameOverwrites { get; set; } = true;

    /// <summary>설정하면 올리기가 <see cref="PartialUploadBytes"/>를 그 경로에 남긴 뒤 이 예외로 실패한다.</summary>
    public Exception? UploadFailure { get; set; }

    /// <summary>올리기 실패 때 서버에 남는 일부 데이터</summary>
    public byte[] PartialUploadBytes { get; set; } = [];

    /// <summary>설정하면 이름 바꾸기가 이 예외로 실패한다.</summary>
    public Exception? RenameFailure { get; set; }

    /// <summary>설정하면 파일 지우기가 이 예외로 실패한다.</summary>
    public Exception? DeleteFailure { get; set; }

    /// <summary>설정하면 내려받을 때 기본 동작 대신 이 동작을 한다(경로, 받는 스트림).</summary>
    public Action<string, Stream>? DownloadOverride { get; set; }

    /// <summary>설정하면 내려받기 시작 전에 부른다(경로).</summary>
    public Action<string>? BeforeDownload { get; set; }

    /// <summary>설정하면 올리기 시작 전에 부른다(경로).</summary>
    public Action<string>? BeforeUpload { get; set; }

    /// <summary>true면 받는 스트림에서 난 예외를 <see cref="FluentFTP.Exceptions.FtpException"/>의 내부 예외로 감싸 올린다.</summary>
    public bool WrapStreamExceptions { get; set; }

    public int ConnectCount { get; private set; }

    /// <summary>접속할 때마다, 그때까지 만든 세션이 모두 해제되어 있었는지</summary>
    public List<bool> AllPreviousDisposedAtConnect { get; } = [];

    public List<FakeSession> Sessions { get; } = [];

    public List<string> ListedPaths { get; } = [];

    public List<string> DownloadedPaths { get; } = [];

    public List<string> UploadedPaths { get; } = [];

    public List<(string From, string To)> Renames { get; } = [];

    public List<string> DeletedPaths { get; } = [];

    public List<string> ExistenceChecks { get; } = [];

    /// <summary>경로를 담아 받은 호출의 수</summary>
    public int PathCallCount => ListedPaths.Count + DownloadedPaths.Count + UploadedPaths.Count + Renames.Count + DeletedPaths.Count + ExistenceChecks.Count;

    public Task<IFtpSession> ConnectAsync(FtpInstance instance, CancellationToken cancellationToken)
    {
        ConnectCount++;
        AllPreviousDisposedAtConnect.Add(Sessions.All(s => s.Disposed));
        if (ConnectFailure is not null)
            throw ConnectFailure;
        FakeSession session = new(this);
        Sessions.Add(session);
        return Task.FromResult<IFtpSession>(session);
    }

    public sealed class FakeSession(FakeFtpSessionFactory owner) : IFtpSession
    {
        public bool Disposed { get; private set; }

        public Encoding Encoding => owner.Encoding;

        public string WorkingDirectory => owner.WorkingDirectory;

        public (string Code, string Message) LastReply => owner.MissingDirectoryReply;

        public Task<bool> DirectoryExistsAsync(string path, CancellationToken cancellationToken)
        {
            owner.ExistenceChecks.Add(path);
            return Task.FromResult(owner.Directories.Contains(path));
        }

        public Task<bool> FileExistsAsync(string path, CancellationToken cancellationToken)
        {
            owner.ExistenceChecks.Add(path);
            return Task.FromResult(owner.Files.ContainsKey(path));
        }

        public Task<IReadOnlyList<FtpListItem>> ListAsync(string path, CancellationToken cancellationToken)
        {
            owner.ListedPaths.Add(path);
            return Task.FromResult(owner.ListItems);
        }

        public async Task DownloadAsync(string path, Stream destination, CancellationToken cancellationToken)
        {
            owner.DownloadedPaths.Add(path);
            owner.BeforeDownload?.Invoke(path);
            try
            {
                if (owner.DownloadOverride is { } custom)
                {
                    custom(path, destination);
                    return;
                }
                if (!owner.Files.TryGetValue(path, out byte[]? bytes))
                    throw new FtpReplyException("550", "File not found");
                for (int offset = 0; offset < bytes.Length; offset += 65536)
                    await destination.WriteAsync(bytes.AsMemory(offset, Math.Min(65536, bytes.Length - offset)), cancellationToken);
            }
            catch (Exception ex) when (owner.WrapStreamExceptions && ex is not FtpReplyException)
            {
                throw new FluentFTP.Exceptions.FtpException("download failed", ex);
            }
        }

        public async Task UploadAsync(Stream source, string path, CancellationToken cancellationToken)
        {
            owner.UploadedPaths.Add(path);
            owner.BeforeUpload?.Invoke(path);
            if (owner.UploadFailure is { } failure)
            {
                owner.Files[path] = owner.PartialUploadBytes;
                throw failure;
            }
            using MemoryStream buffer = new();
            await source.CopyToAsync(buffer, cancellationToken);
            owner.Files[path] = buffer.ToArray();
        }

        public Task RenameAsync(string from, string to, CancellationToken cancellationToken)
        {
            owner.Renames.Add((from, to));
            if (owner.RenameFailure is { } failure)
                throw failure;
            if (!owner.Files.TryGetValue(from, out byte[]? bytes))
                throw new FtpReplyException("550", "No such file");
            if (!owner.RenameOverwrites && owner.Files.ContainsKey(to))
                throw new FtpReplyException("553", "file exists");
            owner.Files.Remove(from);
            owner.Files[to] = bytes;
            return Task.CompletedTask;
        }

        public Task DeleteFileAsync(string path, CancellationToken cancellationToken)
        {
            owner.DeletedPaths.Add(path);
            if (owner.DeleteFailure is { } failure)
                throw failure;
            owner.Files.Remove(path);
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}

/// <summary>시험이 만든 임시 폴더. 끝나면 읽기 전용 속성을 되돌리고 지운다.</summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ftp-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    /// <summary>폴더 안의 경로를 만든다.</summary>
    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        if (!Directory.Exists(Path))
            return;
        foreach (string file in Directory.EnumerateFiles(Path, "*", SearchOption.AllDirectories))
            System.IO.File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(Path, recursive: true);
    }
}

/// <summary>FTP 시험이 함께 쓰는 값과 도우미</summary>
internal static class FtpTestSupport
{
    public const string User = "user-SECRET-7";
    public const string Password = "pw-SECRET-9";

    public static FtpInstance Instance(string name = "test") => new()
    {
        Name = name,
        Host = "ftp.example.com",
        User = User,
        Password = Password,
    };

    public static FtpTools Tools(FakeFtpSessionFactory fake, Func<Guid>? newGuid = null, params FtpInstance[] instances)
    {
        FtpInstance[] registered = instances.Length == 0 ? [Instance()] : instances;
        return new FtpTools(new FtpOptions { Instances = registered }, fake, newGuid);
    }

    /// <summary>"N" 형식이 <c>000…0&lt;value&gt;</c>(마지막 바이트가 value)인 GUID를 늘 돌려준다.</summary>
    public static Func<Guid> FixedGuid(byte value) => () => new Guid(0, 0, 0, [0, 0, 0, 0, 0, 0, 0, value]);

    /// <summary>세 Tool을 같은 모양으로 부른다. <paramref name="tool"/>은 list, download, upload.</summary>
    public static Task<string> CallAsync(FtpTools tools, string tool, string? instance, string? remotePath, CancellationToken cancellationToken,
        string? content = null, string? contentBase64 = null, string? localPath = null, bool? overwrite = null)
        => tool switch
        {
            "list" => tools.ListDirectory(instance, remotePath, cancellationToken),
            "download" => tools.DownloadFile(instance, remotePath, localPath, overwrite, cancellationToken),
            "upload" => tools.UploadFile(instance, remotePath, content, contentBase64, localPath, overwrite, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(tool)),
        };

    /// <summary>업로드에 쓸 기본 내용(<c>content=x</c>)을 붙여 세 Tool을 부른다.</summary>
    public static Task<string> CallWithDefaultsAsync(FtpTools tools, string tool, string? remotePath, CancellationToken cancellationToken, bool? overwrite = null)
        => CallAsync(tools, tool, "test", remotePath, cancellationToken, content: tool == "upload" ? "x" : null, overwrite: overwrite);
}

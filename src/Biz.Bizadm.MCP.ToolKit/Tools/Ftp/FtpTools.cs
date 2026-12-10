using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

using Biz.Bizadm.MCP.ToolKit.Ftp;
using Biz.Bizadm.MCP.ToolKit.NuGet;
using FluentFTP;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Biz.Bizadm.MCP.ToolKit.Tools.Ftp;

/// <summary>평문 FTP 서버의 폴더 목록을 보고 파일을 내려받고 올리는 Tool</summary>
[McpServerToolType]
public sealed class FtpTools
{
    private const int MaxContentBytes = 5 * 1024 * 1024;
    private const string LocalPathFormatError = "localPath must be an absolute local file path; UNC and device paths are not allowed.";
    private const string LocalPathExistsError = "localPath already exists. Set overwrite=true to replace it.";
    private const string RemoteDirectoryMissing = "remote directory does not exist.";

    private const string InstanceDescription = "FTP 인스턴스 이름(필수, 대소문자 무시). ftp_list_instances로 확인";
    private const string RemotePathNote = "원격 경로는 '/'를 구분자로 쓴다. '\\'는 '/'로, 잇단 '/'는 하나로 바꾸고 앞뒤 스페이스와 끝의 '/'를 뗀다. "
        + "'/'로 시작하지 않으면 로그인한 뒤의 기본 폴더 기준 상대 경로이며, '.'·'..' 조각은 풀지 않고 그대로 서버에 보낸다. "
        + "제어 문자와 % ; | 및 방향 제어 문자(U+202A~U+202E, U+2066~U+2069)가 든 경로는 서버에 보내지 않고 오류다";
    private const string LocalPathNote = "MCP 서버 호스트의 절대 로컬 경로. Windows는 드라이브 경로만, 그 밖의 OS는 '/'로 시작하고 '//'로 시작하지 않는 경로만 받는다(UNC·장치 경로 거부)";

    private static readonly JsonSerializerOptions JsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly FtpOptions _options;
    private readonly IFtpSessionFactory _factory;
    private readonly Func<Guid> _newGuid;
    private readonly Dictionary<string, FtpInstance> _instances;

    /// <summary>DI에 등록한 FTP 옵션과 세션 팩터리로 Tool을 만든다. <see cref="FtpMcpServerBuilderExtensions.WithFtpTools"/>로 등록해야 한다.</summary>
    /// <param name="services">서비스 공급자</param>
    public FtpTools(IServiceProvider services)
        : this(services.GetRequiredService<FtpOptions>(), services.GetRequiredService<IFtpSessionFactory>())
    {
    }

    internal FtpTools(FtpOptions options, IFtpSessionFactory factory, Func<Guid>? newGuid = null)
    {
        _options = options;
        _factory = factory;
        _newGuid = newGuid ?? Guid.NewGuid;
        _instances = options.Instances.ToDictionary(i => i.Name, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>등록한 FTP 인스턴스 목록을 조회한다.</summary>
    [McpServerTool(Name = "ftp_list_instances", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("등록한 FTP 인스턴스의 이름, 용도 설명, 호스트, 포트(생략했으면 21), 파일 이름 인코딩(Utf8, Cp949, 지정하지 않았으면 Auto)을 [{name, description, host, port, nameEncoding}] 배열로 조회한다. 사용자와 비밀번호는 넣지 않는다. 다른 ftp_* Tool의 instance 인자로 이름을 쓴다.")]
    public string ListInstances() => new JsonArray([.. _options.Instances.Select(i => (JsonNode)new JsonObject
    {
        ["name"] = i.Name,
        ["description"] = i.Description,
        ["host"] = i.Host,
        ["port"] = i.Port ?? 21,
        ["nameEncoding"] = i.NameEncoding?.ToString() ?? "Auto",
    })]).ToJsonString(JsonOptions);

    /// <summary>원격 폴더의 항목을 조회한다.</summary>
    [McpServerTool(Name = "ftp_list_directory", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = true)]
    [Description("FTP 서버의 폴더 항목을 서버가 준 순서대로 [{name, path, type, size, modified}] 배열로 반환한다. '.'과 '..'은 넣지 않고 개수 상한은 없다. "
        + "type은 file·directory·link, size는 서버가 크기를 주지 않으면 null, modified는 서버가 준 시각을 시간대 변환 없이 yyyy-MM-ddTHH:mm:ss로 쓰고 없으면 null이다. "
        + "숨김 파일을 보이게 하는 비표준 옵션(LIST -a)은 보내지 않는다. 폴더가 없거나 폴더가 아니면 오류다. 호출마다 서버에 새로 접속한다.")]
    public async Task<string> ListDirectory(
        [Description(InstanceDescription)] string? instance = null,
        [Description("목록을 볼 원격 폴더(선택). 생략하면 로그인한 뒤의 기본 폴더. " + RemotePathNote)] string? remotePath = null,
        CancellationToken cancellationToken = default)
    {
        FtpInstance target = Resolve(instance);
        string? received = Given(remotePath) ? remotePath : null;
        string? cleaned = received is null ? null : CleanPath(received);

        try
        {
            await using IFtpSession session = await _factory.ConnectAsync(target, cancellationToken).ConfigureAwait(false);
            string path = received is null || cleaned is null
                ? session.WorkingDirectory
                : PrepareRemotePath(session, target, "list", received, cleaned);
            if (!await session.DirectoryExistsAsync(path, cancellationToken).ConfigureAwait(false))
            {
                (string code, string message) = session.LastReply;
                throw FtpFailure(target, "list", received, $"{code} {message}");
            }

            IReadOnlyList<FtpListItem> items = await session.ListAsync(path, cancellationToken).ConfigureAwait(false);
            return new JsonArray([.. items.Where(i => i.Name is not ("." or "..")).Select(ToJson)]).ToJsonString(JsonOptions);
        }
        catch (Exception ex) when (ex is not (McpException or OperationCanceledException))
        {
            throw FtpFailure(target, "list", received, Summary(ex), ex);
        }
    }

    /// <summary>원격 파일을 내려받는다.</summary>
    [McpServerTool(Name = "ftp_download_file", ReadOnly = false, Idempotent = true, Destructive = true, OpenWorld = true)]
    [Description("FTP 서버의 파일을 바이트 그대로 내려받는다. 파일이 5MiB(5242880바이트) 이하면 내용 전체가 엄격한 UTF-8이면 text, 아니면 contentBase64(base64)로 반환하고(확장자와 상관없음), "
        + "5MiB를 넘으면 localPath가 필수이며 결과에 text·contentBase64가 없다. localPath를 주면 MCP 서버 호스트에 저장하고 정규화한 경로를 savedPath로 반환한다. "
        + "저장은 같은 폴더의 임시 파일(~ftp-<GUID 32자>.tmp)에 받은 뒤 localPath로 옮기며, 실패하면 localPath의 기존 파일은 바뀌지 않는다. localPath의 상위 폴더가 없으면 만들지 않고 오류다. "
        + "반환: {savedPath?, text? 또는 contentBase64?}. 호출마다 서버에 새로 접속한다.")]
    public async Task<string> DownloadFile(
        [Description(InstanceDescription)] string? instance = null,
        [Description("내려받을 원격 파일(필수). " + RemotePathNote)] string? remotePath = null,
        [Description("저장할 MCP 서버 호스트 경로(선택, 파일이 5MiB를 넘으면 필수). " + LocalPathNote)] string? localPath = null,
        [Description("localPath에 파일이 있을 때 덮어쓸지(선택, 기본 false). false면 서버에 접속하지 않고 오류. localPath가 폴더면 이 값과 상관없이 오류")] bool? overwrite = null,
        CancellationToken cancellationToken = default)
    {
        FtpInstance target = Resolve(instance);
        if (!Given(remotePath))
            throw new McpException("remotePath is required.");
        string received = remotePath;
        string cleaned = CleanPath(received);

        string? localFull = null;
        string? tempName = null;
        if (Given(localPath))
        {
            localFull = LocalFullPath(localPath);
            if (Directory.Exists(localFull))
                throw new McpException("localPath is a directory.");
            if (File.Exists(localFull) && overwrite != true)
                throw new McpException(LocalPathExistsError);
            tempName = $"~ftp-{_newGuid():N}.tmp";
            RequireLocalFolder(localFull, tempName);
        }

        FileStream? tempFile = null;
        string? tempPath = null;
        try
        {
            await using IFtpSession session = await _factory.ConnectAsync(target, cancellationToken).ConfigureAwait(false);
            string path = PrepareRemotePath(session, target, "download", received, cleaned);

            if (localFull is not null && tempName is not null)
            {
                string created = Path.Combine(Path.GetDirectoryName(localFull) ?? localFull, tempName);
                tempFile = CreateTempFile(created);
                tempPath = created;
            }

            using DownloadSink sink = new(tempFile);
            await session.DownloadAsync(path, sink, cancellationToken).ConfigureAwait(false);

            JsonObject result = [];
            if (localFull is not null && tempFile is not null && tempPath is not null)
            {
                await CloseTempFileAsync(tempFile).ConfigureAwait(false);
                tempFile = null;
                MoveTempFile(tempPath, localFull, overwrite == true);
                tempPath = null;
                result["savedPath"] = localFull;
            }
            if (sink.IsComplete)
            {
                byte[] content = sink.Content;
                try
                {
                    result["text"] = new UTF8Encoding(false, true).GetString(content);
                }
                catch (DecoderFallbackException)
                {
                    result["contentBase64"] = Convert.ToBase64String(content);
                }
            }
            return result.ToJsonString(JsonOptions);
        }
        catch (Exception ex)
        {
            string? deleteFailure = tempPath is null ? null : DeleteTempFile(tempFile, tempPath);
            if (ex is OperationCanceledException)
                throw;
            throw DownloadFailure(target, received, ex, tempPath, deleteFailure);
        }
    }

    /// <summary>원격 파일을 올린다.</summary>
    [McpServerTool(Name = "ftp_upload_file", ReadOnly = false, Idempotent = false, Destructive = true, OpenWorld = true)]
    [Description("FTP 서버에 파일을 바이트 그대로 올린다. content(BOM 없는 UTF-8로 올림), contentBase64, localPath(MCP 서버 호스트의 파일) 가운데 정확히 하나를 준다. "
        + "content·contentBase64는 올릴 바이트가 5MiB(5242880바이트) 이하여야 하고 빈 문자열이면 0바이트를 올린다. localPath는 크기 상한이 없고 0바이트 파일도 올린다. "
        + "항상 같은 폴더의 임시 이름(<파일 이름>.<GUID 32자>.tmp)으로 올린 뒤 이름을 바꾸므로 실패해도 remotePath의 기존 파일은 바뀌지 않는다(실패하면 임시 파일을 지운다). "
        + "원격 상위 폴더가 없으면 만들지 않고 오류다. 반환: {remotePath(정리한 전체 경로), size(올린 바이트 수)}. 호출마다 서버에 새로 접속한다.")]
    public async Task<string> UploadFile(
        [Description(InstanceDescription)] string? instance = null,
        [Description("올릴 원격 파일 경로(필수). " + RemotePathNote)] string? remotePath = null,
        [Description("올릴 텍스트(선택). BOM 없는 UTF-8 바이트로 5MiB 이하. content·contentBase64·localPath 중 정확히 하나")] string? content = null,
        [Description("올릴 내용의 base64(선택). 디코딩한 바이트로 5MiB 이하. content·contentBase64·localPath 중 정확히 하나")] string? contentBase64 = null,
        [Description("올릴 MCP 서버 호스트 파일(선택, 크기 상한 없음). content·contentBase64·localPath 중 정확히 하나. " + LocalPathNote)] string? localPath = null,
        [Description("remotePath에 파일이 있을 때 덮어쓸지(선택, 기본 false). false면 오류")] bool? overwrite = null,
        CancellationToken cancellationToken = default)
    {
        FtpInstance target = Resolve(instance);
        if (!Given(remotePath))
            throw new McpException("remotePath is required.");
        string received = remotePath;
        string cleaned = CleanPath(received);

        int provided = (content is null ? 0 : 1) + (contentBase64 is null ? 0 : 1) + (Given(localPath) ? 1 : 0);
        if (provided != 1)
            throw new McpException("Provide exactly one of content, contentBase64, or localPath.");

        byte[]? bytes = null;
        string? localFull = null;
        if (content is not null)
        {
            UTF8Encoding utf8 = new(false);
            if (utf8.GetByteCount(content) > MaxContentBytes)
                throw new McpException($"content exceeds {MaxContentBytes} bytes.");
            bytes = utf8.GetBytes(content);
        }
        else if (contentBase64 is not null)
        {
            byte[] buffer = new byte[(contentBase64.Length / 4 + 1) * 3];
            if (!Convert.TryFromBase64String(contentBase64, buffer, out int written))
                throw new McpException("contentBase64 is not valid base64.");
            if (written > MaxContentBytes)
                throw new McpException($"contentBase64 exceeds {MaxContentBytes} bytes.");
            bytes = buffer[..written];
        }
        else if (Given(localPath))
        {
            localFull = LocalFullPath(localPath);
            if (!File.Exists(localFull))
                throw new McpException($"localPath was not found: {localPath}");
        }

        try
        {
            await using IFtpSession session = await _factory.ConnectAsync(target, cancellationToken).ConfigureAwait(false);
            string full = PrepareRemotePath(session, target, "upload", received, cleaned);
            string parent = ParentOf(full);
            if (!await session.DirectoryExistsAsync(parent, cancellationToken).ConfigureAwait(false))
                throw FtpFailure(target, "upload", received, RemoteDirectoryMissing);
            if (overwrite != true && await session.FileExistsAsync(full, cancellationToken).ConfigureAwait(false))
                throw FtpFailure(target, "upload", received, "remote file already exists. Set overwrite=true to replace it.");

            await using Stream source = localFull is null ? new MemoryStream(bytes ?? [], writable: false) : new LocalReadStream(OpenLocalFile(localFull));
            long size = source.Length;
            string temp = $"{full}.{_newGuid():N}.tmp";
            bool uploading = true;
            try
            {
                await session.UploadAsync(source, temp, cancellationToken).ConfigureAwait(false);
                uploading = false;
                await session.RenameAsync(temp, full, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                if (uploading && !await DirectoryStillExistsAsync(session, parent, cancellationToken).ConfigureAwait(false))
                    throw FtpFailure(target, "upload", received, RemoteDirectoryMissing, ex);
                string? deleteFailure = await TryDeleteRemoteAsync(session, temp, cancellationToken).ConfigureAwait(false);
                string message = FindInChain<LocalReadException>(ex) is { } localRead
                    ? $"localPath could not be read: {localRead.Message}"
                    : FtpFailure(target, "upload", received, Summary(ex), ex).Message;
                throw new McpException(deleteFailure is null ? message : $"{message}; temporary file {temp} could not be deleted: {deleteFailure}", ex);
            }

            return new JsonObject { ["remotePath"] = full, ["size"] = size }.ToJsonString(JsonOptions);
        }
        catch (Exception ex) when (ex is not (McpException or OperationCanceledException))
        {
            throw FtpFailure(target, "upload", received, Summary(ex), ex);
        }
    }

    private FtpInstance Resolve(string? instance)
    {
        string names = string.Join(", ", _options.Instances.Select(i => i.Name));
        if (!Given(instance))
            throw new McpException($"instance is required. Registered instances: {names}");
        return _instances.TryGetValue(instance, out FtpInstance? found)
            ? found
            : throw new McpException($"Unknown FTP instance '{instance}'. Registered instances: {names}");
    }

    // 스페이스(U+0020)만 있는 값은 주지 않은 것으로 본다
    private static bool Given([NotNullWhen(true)] string? value) => value is not null && value.Trim(' ').Length > 0;

    /// <summary>받은 경로의 <c>\</c>를 <c>/</c>로 바꾸고 잇단 <c>/</c>를 줄인 뒤, 앞뒤 스페이스와 끝의 <c>/</c>(경로가 <c>/</c> 하나뿐이면 남김)를 더 뗄 것이 없을 때까지 뗀다.</summary>
    internal static string CleanPath(string path)
    {
        StringBuilder collapsed = new(path.Length);
        foreach (char c in path)
        {
            char current = c == '\\' ? '/' : c;
            if (current == '/' && collapsed.Length > 0 && collapsed[^1] == '/')
                continue;
            collapsed.Append(current);
        }

        string value = collapsed.ToString();
        while (true)
        {
            string trimmed = value.Trim(' ');
            if (trimmed.Length > 1 && trimmed[^1] == '/')
                trimmed = trimmed[..^1];
            if (trimmed == value)
                return value;
            value = trimmed;
        }
    }

    /// <summary>정리한 경로가 <c>/</c>로 시작하면 그 값, 아니면 기본 폴더와 사이에 <c>/</c>가 하나만 오게 이은 값이다.</summary>
    internal static string FullRemotePath(string workingDirectory, string cleaned)
    {
        if (cleaned.StartsWith('/'))
            return cleaned;
        return workingDirectory.EndsWith('/') ? workingDirectory + cleaned : $"{workingDirectory}/{cleaned}";
    }

    private static string ParentOf(string fullPath)
    {
        int index = fullPath.LastIndexOf('/');
        return index <= 0 ? "/" : fullPath[..index];
    }

    // 접속한 뒤, 경로를 담은 명령을 보내기 전에 인코딩과 거부 문자를 직접 검사한다
    private static string PrepareRemotePath(IFtpSession session, FtpInstance target, string action, string received, string cleaned)
    {
        string full = FullRemotePath(session.WorkingDirectory, cleaned);

        Encoding strict = (Encoding)session.Encoding.Clone();
        strict.EncoderFallback = EncoderFallback.ExceptionFallback;
        try
        {
            _ = strict.GetByteCount(full);
        }
        catch (EncoderFallbackException)
        {
            throw new McpException($"remotePath cannot be encoded in {EncodingName(session.Encoding)}.");
        }

        if (cleaned.Any(IsRejectedCharacter))
            throw FtpFailure(target, action, received, "remotePath contains a character that is not allowed.");
        return full;
    }

    private static string EncodingName(Encoding encoding) => encoding.CodePage switch
    {
        65001 => "UTF-8",
        949 => "CP949",
        20127 => "ASCII",
        _ => encoding.WebName,
    };

    private static bool IsRejectedCharacter(char c)
        => c <= '\u001F' || c is '%' or ';' or '|' or '\u007F' || c is >= '‪' and <= '‮' || c is >= '⁦' and <= '⁩';

    private static McpException FtpFailure(FtpInstance target, string action, string? received, string summary, Exception? inner = null)
        => new(received is null
            ? $"FTP '{target.Name}' {action} failed: {summary}"
            : $"FTP '{target.Name}' {action} {received} failed: {summary}", inner);

    private static string Summary(Exception exception)
        => FindInChain<FtpReplyException>(exception) is { } reply ? $"{reply.Code} {reply.ReplyMessage}" : exception.Message;

    private static T? FindInChain<T>(Exception exception) where T : Exception
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is T match)
                return match;
        }
        return null;
    }

    private static JsonNode ToJson(FtpListItem item) => new JsonObject
    {
        ["name"] = item.Name,
        ["path"] = item.FullName,
        ["type"] = item.Type switch
        {
            FtpObjectType.Directory => "directory",
            FtpObjectType.Link => "link",
            _ => "file",
        },
        ["size"] = item.Size >= 0 ? JsonValue.Create(item.Size) : null,
        ["modified"] = item.Modified == DateTime.MinValue ? null : item.Modified.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
    };

    private static async Task<bool> DirectoryStillExistsAsync(IFtpSession session, string path, CancellationToken cancellationToken)
    {
        try
        {
            return await session.DirectoryExistsAsync(path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return true;
        }
    }

    private static async Task<string?> TryDeleteRemoteAsync(IFtpSession session, string path, CancellationToken cancellationToken)
    {
        try
        {
            await session.DeleteFileAsync(path, cancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Summary(ex);
        }
    }

    private static string LocalFullPath(string localPath)
    {
        if (!NuGetPackageFile.IsLocalAbsolute(localPath, OperatingSystem.IsWindows()))
            throw new McpException(LocalPathFormatError);
        try
        {
            return Path.GetFullPath(localPath);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new McpException(LocalPathFormatError, ex);
        }
    }

    // 상위 폴더가 없으면 임시 파일 경로를 열어 본 예외의 메시지로 로컬 쓰기 오류를 만든다
    private static void RequireLocalFolder(string localFull, string tempName)
    {
        string folder = Path.GetDirectoryName(localFull) ?? localFull;
        if (Directory.Exists(folder))
            return;
        string probe = Path.Combine(folder, tempName);
        try
        {
            using FileStream created = new(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new McpException($"localPath could not be written: {ex.Message}", ex);
        }
        DeleteQuietly(probe);
    }

    private static FileStream CreateTempFile(string path)
    {
        try
        {
            return new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new McpException($"localPath could not be written: {ex.Message}", ex);
        }
    }

    private static async Task CloseTempFileAsync(FileStream tempFile)
    {
        try
        {
            await tempFile.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new McpException($"localPath could not be written: {ex.Message}", ex);
        }
    }

    private static void MoveTempFile(string tempPath, string localFull, bool overwrite)
    {
        try
        {
            File.Move(tempPath, localFull, overwrite);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (!overwrite && File.Exists(localFull))
                throw new McpException(LocalPathExistsError, ex);
            throw new McpException($"localPath could not be written: {ex.Message}", ex);
        }
    }

    // 임시 파일을 닫고 지운다. 지우지 못하면 그 예외 메시지를 돌려준다.
    private static string? DeleteTempFile(FileStream? tempFile, string tempPath)
    {
        try
        {
            tempFile?.Dispose();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 닫기에 실패해도 지우기를 시도한다
        }
        try
        {
            File.Delete(tempPath);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ex.Message;
        }
    }

    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 방금 만든 확인용 파일이라 못 지워도 결과에 영향이 없다
        }
    }

    private static FileStream OpenLocalFile(string localFull)
    {
        try
        {
            return new FileStream(localFull, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.SequentialScan);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new McpException($"localPath could not be read: {ex.Message}", ex);
        }
    }

    private static McpException DownloadFailure(FtpInstance target, string received, Exception exception, string? tempPath, string? deleteFailure)
    {
        McpException error = exception switch
        {
            McpException known => known,
            _ when FindInChain<FileTooLargeException>(exception) is not null
                => FtpFailure(target, "download", received, $"file is larger than {MaxContentBytes} bytes. Provide localPath to save on the MCP server host.", exception),
            _ when FindInChain<LocalWriteException>(exception) is { } local
                => new McpException($"localPath could not be written: {local.Message}", exception),
            _ => FtpFailure(target, "download", received, Summary(exception), exception),
        };
        return deleteFailure is null
            ? error
            : new McpException($"{error.Message}; temporary file {tempPath} could not be deleted: {deleteFailure}", exception);
    }

    /// <summary>상한을 넘게 받으려 할 때 받는 쪽이 던진다.</summary>
    private sealed class FileTooLargeException() : Exception($"file is larger than {MaxContentBytes} bytes");

    /// <summary>임시 파일에 쓰다 난 로컬 입출력 오류를 소켓 쪽 오류와 구분하려고 감싼다.</summary>
    private sealed class LocalWriteException(Exception inner) : Exception(inner.Message, inner);

    /// <summary>올릴 로컬 파일을 읽다 난 입출력 오류를 소켓 쪽 오류와 구분하려고 감싼다.</summary>
    private sealed class LocalReadException(Exception inner) : Exception(inner.Message, inner);

    /// <summary>올릴 로컬 파일을 읽을 때 난 입출력 오류를 <see cref="LocalReadException"/>으로 바꾸고, 나머지 동작은 그 파일에 맡긴다.</summary>
    private sealed class LocalReadStream(FileStream file) : Stream
    {
        public override bool CanRead => file.CanRead;

        public override bool CanSeek => file.CanSeek;

        public override bool CanWrite => false;

        public override long Length => file.Length;

        public override long Position
        {
            get => file.Position;
            set => file.Position = value;
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            try
            {
                return file.Read(buffer);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new LocalReadException(ex);
            }
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            try
            {
                return await file.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new LocalReadException(ex);
            }
        }

        public override long Seek(long offset, SeekOrigin origin) => file.Seek(offset, origin);

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                file.Dispose();
            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            await file.DisposeAsync().ConfigureAwait(false);
            await base.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>받은 내용을 임시 파일에 쓰고, 상한까지만 메모리에 모은다. 임시 파일이 없으면 상한을 넘기는 순간 <see cref="FileTooLargeException"/>을 던진다.</summary>
    private sealed class DownloadSink(FileStream? file) : Stream
    {
        private readonly MemoryStream _buffer = new();
        private long _total;

        /// <summary>받은 내용 전체가 상한 이하라 <see cref="Content"/>가 전체 내용이다.</summary>
        public bool IsComplete => _total <= MaxContentBytes;

        public byte[] Content => _buffer.ToArray();

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => _total;

        public override long Position
        {
            get => _total;
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
            try
            {
                file?.Flush();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new LocalWriteException(ex);
            }
        }

        public override async Task FlushAsync(CancellationToken cancellationToken)
        {
            if (file is null)
                return;
            try
            {
                await file.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new LocalWriteException(ex);
            }
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            Reserve(buffer.Length);
            if (file is not null)
            {
                try
                {
                    file.Write(buffer);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    throw new LocalWriteException(ex);
                }
            }
            Collect(buffer);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Reserve(buffer.Length);
            if (file is not null)
            {
                try
                {
                    await file.WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    throw new LocalWriteException(ex);
                }
            }
            Collect(buffer.Span);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _buffer.Dispose();
            base.Dispose(disposing);
        }

        // 임시 파일이 없으면 상한을 넘겨 받지 않는다
        private void Reserve(int count)
        {
            if (file is null && _total + count > MaxContentBytes)
                throw new FileTooLargeException();
        }

        private void Collect(ReadOnlySpan<byte> data)
        {
            if (_total + data.Length <= MaxContentBytes)
                _buffer.Write(data);
            _total += data.Length;
        }
    }
}

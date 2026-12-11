using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

using Biz.Bizadm.MCP.ToolKit.CodeSemantic;
using Biz.Bizadm.MCP.ToolKit.Tools.CodeSemantic;
using Microsoft.Extensions.DependencyInjection;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeSemantic;

/// <summary>등록할 루트 하나. <see cref="SolutionPath"/>는 <c>Root</c> 폴더 기준 상대 경로이거나 절대 경로다.</summary>
internal sealed record SemanticRootSpec(string Name, string SolutionPath, string? Configuration = null, string? Description = null);

/// <summary>시험마다 따로 만들고 지우는 임시 작업 폴더. <see cref="Base"/> 아래 <see cref="Root"/>가 루트 폴더다.</summary>
internal sealed class SemanticWorkArea : IDisposable
{
    private static readonly TimeSpan RestoreTimeout = TimeSpan.FromSeconds(120);

    public SemanticWorkArea()
    {
        Base = Path.Combine(Path.GetTempPath(), "code-semantic-" + Guid.NewGuid().ToString("N"));
        Root = Path.Combine(Base, "Root");
        Directory.CreateDirectory(Root);
    }

    public string Base { get; }

    public string Root { get; }

    public string FullPath(string relative) => Path.GetFullPath(Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar)));

    /// <summary>BOM 없는 UTF-8, 줄 끝 <c>\n</c>으로 파일을 쓴다. 폴더가 없으면 만든다.</summary>
    public string Write(string relative, string content)
    {
        string full = FullPath(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content.Replace("\r\n", "\n"), new UTF8Encoding(false));
        return full;
    }

    /// <summary>파일을 쓰고 마지막 쓴 시각을 이전 값(없으면 지금)보다 2초 뒤로 정한다.</summary>
    public string Touch(string relative, string content)
    {
        string full = FullPath(relative);
        DateTime previous = File.Exists(full) ? File.GetLastWriteTimeUtc(full) : DateTime.UtcNow;
        Write(relative, content);
        File.SetLastWriteTimeUtc(full, previous.AddSeconds(2));
        return full;
    }

    /// <summary>바이트를 그대로 파일에 쓰고 마지막 쓴 시각을 이전 값(없으면 지금)보다 2초 뒤로 정한다.</summary>
    public string TouchBytes(string relative, byte[] content)
    {
        string full = FullPath(relative);
        DateTime previous = File.Exists(full) ? File.GetLastWriteTimeUtc(full) : DateTime.UtcNow;
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, content);
        File.SetLastWriteTimeUtc(full, previous.AddSeconds(2));
        return full;
    }

    public void Delete(string relative) => File.Delete(FullPath(relative));

    public string Read(string relative) => File.ReadAllText(FullPath(relative));

    /// <summary><c>dotnet restore</c>를 돌려 종료 코드 0을 요구한다.</summary>
    public void Restore(string relative)
    {
        using Process process = new();
        process.StartInfo.FileName = "dotnet";
        process.StartInfo.ArgumentList.Add("restore");
        process.StartInfo.ArgumentList.Add(FullPath(relative));
        process.StartInfo.ArgumentList.Add("--disable-build-servers");
        process.StartInfo.WorkingDirectory = Base;
        process.StartInfo.RedirectStandardOutput = true;
        process.StartInfo.RedirectStandardError = true;
        process.StartInfo.UseShellExecute = false;

        StringBuilder output = new();
        process.OutputDataReceived += (_, args) => { lock (output) output.AppendLine(args.Data); };
        process.ErrorDataReceived += (_, args) => { lock (output) output.AppendLine(args.Data); };
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!process.WaitForExit(RestoreTimeout))
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail($"dotnet restore timed out: {relative}");
        }

        process.WaitForExit();
        string text;
        lock (output)
            text = output.ToString();
        Assert.AreEqual(0, process.ExitCode, $"dotnet restore failed: {relative}{Environment.NewLine}{text}");
    }

    /// <summary>파일 글에서 <paramref name="marker"/>의 <paramref name="occurrence"/>번째 등장 위치의 줄·열(1부터)을 돌려준다.</summary>
    public (int Line, int Column) Locate(string relative, string marker, int occurrence = 1, int offset = 0)
    {
        string text = Read(relative);
        int index = -1;
        for (int i = 0; i < occurrence; i++)
        {
            index = text.IndexOf(marker, index + 1, StringComparison.Ordinal);
            Assert.AreNotEqual(-1, index, $"marker #{occurrence} not found in {relative}: {marker}");
        }

        index += offset;
        int line = 1 + text.Take(index).Count(c => c == '\n');
        int lineStart = text.LastIndexOf('\n', Math.Max(index - 1, 0));
        lineStart = index == 0 ? -1 : lineStart;
        return (line, index - lineStart);
    }

    public SemanticServer StartServer(params SemanticRootSpec[] roots)
        => new(roots.Select(r => new CodeSemanticRoot
        {
            Name = r.Name,
            SolutionPath = Path.IsPathFullyQualified(r.SolutionPath) ? r.SolutionPath : FullPath(r.SolutionPath),
            Configuration = r.Configuration,
            Description = r.Description,
        }));

    public void Dispose()
    {
        if (!Directory.Exists(Base))
            return;
        foreach (string entry in Directory.EnumerateFileSystemEntries(Base, "*", SearchOption.AllDirectories))
            File.SetAttributes(entry, FileAttributes.Normal);
        Directory.Delete(Base, recursive: true);
    }
}

/// <summary>등록한 서버의 Tool·캐시·서비스 공급자. 닫으면 열린 작업 공간과 BuildHost 프로세스를 닫는다.</summary>
internal sealed class SemanticServer : IDisposable
{
    private readonly ServiceProvider _provider;

    public SemanticServer(IEnumerable<CodeSemanticRoot> roots)
    {
        CodeSemanticRoot[] copy = [.. roots];
        ServiceCollection services = new();
        services.AddMcpServer().WithCodeSemanticTools(options =>
        {
            foreach (CodeSemanticRoot root in copy)
                options.Roots.Add(root);
        });
        _provider = services.BuildServiceProvider();
        Tool = new CodeSemanticTools(_provider);
        Cache = _provider.GetRequiredService<CodeWorkspaceCache>();
        Options = _provider.GetRequiredService<CodeSemanticOptions>();
    }

    public CodeSemanticTools Tool { get; }

    public CodeWorkspaceCache Cache { get; }

    public CodeSemanticOptions Options { get; }

    public IServiceProvider Provider => _provider;

    public Task<string> FindRawAsync(string? root, string? path, int? line, int? column = null, string? name = null, int? limit = null, CancellationToken cancellationToken = default)
        => Tool.FindReferences(root, path, line, column, name, limit, cancellationToken);

    public async Task<JsonNode> FindAsync(string? root, string? path, int? line, int? column = null, string? name = null, int? limit = null, CancellationToken cancellationToken = default)
        => JsonNode.Parse(await FindRawAsync(root, path, line, column, name, limit, cancellationToken))!;

    public Task<string> InfoRawAsync(string? root, string? path, int? line, int? column = null, string? name = null, CancellationToken cancellationToken = default)
        => Tool.SymbolInfo(root, path, line, column, name, cancellationToken);

    public async Task<JsonNode> InfoAsync(string? root, string? path, int? line, int? column = null, string? name = null, CancellationToken cancellationToken = default)
        => JsonNode.Parse(await InfoRawAsync(root, path, line, column, name, cancellationToken))!;

    public void Dispose() => _provider.Dispose();
}

internal static class SemanticAssert
{
    public static JsonNode Parse(string json) => JsonNode.Parse(json)!;

    /// <summary>응답에서 <c>경로:줄:열</c> 목록을 결과 순서로 꺼낸다.</summary>
    public static List<string> Refs(JsonNode response)
        => [.. response["files"]!.AsArray().SelectMany(file => file!["references"]!.AsArray()
            .Select(r => $"{file["path"]!.GetValue<string>()}:{r!["line"]!.GetValue<int>()}:{r["column"]!.GetValue<int>()}"))];

    public static void AreSame(JsonNode expected, JsonNode actual, string? message = null)
        => Assert.IsTrue(JsonNode.DeepEquals(expected, actual), $"{message}{Environment.NewLine}expected: {expected.ToJsonString()}{Environment.NewLine}actual:   {actual.ToJsonString()}");

    /// <summary>조건이 참이 될 때까지 30초 안에서 기다린다.</summary>
    public static async Task WaitUntilAsync(Func<bool> condition, string description)
    {
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(30));
        while (!condition())
        {
            try
            {
                await Task.Delay(20, timeout.Token);
            }
            catch (OperationCanceledException)
            {
                Assert.Fail($"Timed out waiting for: {description}");
            }
        }
    }

    public static string FilesText(JsonNode response)
        => string.Join(", ", response["files"]!.AsArray().Select(f => f!["path"]!.GetValue<string>()));
}

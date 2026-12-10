using System.ComponentModel;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

using Biz.Bizadm.MCP.ToolKit.AgentResource;
using Biz.Bizadm.MCP.ToolKit.CodeAnalysis;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Biz.Bizadm.MCP.ToolKit.Tools.CodeAnalysis;

/// <summary>등록한 루트 아래 C# 파일의 선언 구조를 보여 주고 이름으로 선언을 찾는 읽기 전용 Tool</summary>
[McpServerToolType]
public sealed class CodeAnalysisTools
{
    private const long MaxFileBytes = 5L * 1024 * 1024;
    private const int MaxResponseChars = 50_000;
    private const int DefaultLimit = 25;
    private const int MinLimit = 1;
    private const int MaxLimit = 100;
    private const string TargetExtension = ".cs";
    private const string KindName = "code root";

    private static readonly JsonSerializerOptions JsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static readonly EnumerationOptions ListingOptions = new() { AttributesToSkip = 0 };

    private readonly CodeAnalysisOptions _options;
    private readonly Dictionary<string, CodeRoot> _roots;

    /// <summary>DI에 등록한 코드 분석 옵션으로 Tool을 만든다. <see cref="Microsoft.Extensions.DependencyInjection.CodeAnalysisMcpServerBuilderExtensions.WithCodeAnalysisTools"/>로 등록해야 한다.</summary>
    /// <param name="options">등록 때 검사한 루트 옵션</param>
    public CodeAnalysisTools(CodeAnalysisOptions options)
    {
        _options = options;
        _roots = options.Roots.ToDictionary(r => r.Name, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>등록한 루트의 이름과 설명을 조회한다.</summary>
    [McpServerTool(Name = "code_list_roots", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("등록한 코드 루트의 이름과 설명을 [{name, description}] 배열로 조회한다. 설명이 없으면 description은 null이다. 루트 폴더의 경로는 돌려주지 않는다. code_outline과 code_find_declarations의 root 인자로 이름을 쓴다.")]
    public string ListRoots() => new JsonArray([.. _options.Roots.Select(r => (JsonNode)new JsonObject
    {
        ["name"] = r.Name,
        ["description"] = r.Description,
    })]).ToJsonString(JsonOptions);

    /// <summary>C# 파일 하나의 선언 구조를 조회한다.</summary>
    [McpServerTool(Name = "code_outline", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("C#(.cs) 파일 하나를 구문 분석해 선언(네임스페이스·형식·멤버) 구조를 {path, lines, parseErrors, declarations, inactiveLines?} 로 돌려준다. "
        + "declarations의 항목은 {kind, name, line, endLine, signature, members?}이며 members에 자식 선언이 들어 있다(private·접근 한정자가 없는 선언 포함, 지역 함수·람다·문장은 제외). "
        + "line·endLine은 1부터 세는 줄 번호이고 특성 줄은 들고 문서 주석 줄은 들지 않는다. signature는 특성을 뺀 선언 머리 원문이다. "
        + "조건 기호 없이 분석하므로 #if의 꺼진 쪽 선언은 declarations에 없고, 꺼진 구간의 줄 범위가 있으면 inactiveLines [{line, endLine}]로 알린다. "
        + "작은 파일은 개요보다 원본이 짧을 수 있으므로 개요 대신 Read로 바로 읽는 것이 낫다. 파일이 5MiB(5242880바이트)를 넘거나 응답이 50000자를 넘으면 오류다.")]
    public string Outline(
        [Description("루트 이름(필수, 대소문자 무시). code_list_roots로 확인")] string? root = null,
        [Description("루트 기준 상대 경로의 .cs 파일(필수). '/'를 구분자로 쓴다.")] string? path = null)
    {
        CodeRoot target = FindRoot(root);
        if (string.IsNullOrEmpty(path))
            throw new McpException("path is required.");

        string full = ResolvePath(target, path);
        if (!File.Exists(full))
            throw new McpException($"File was not found: {path}");
        if (!IsTargetFile(full))
            throw new McpException($"Not a C# (.cs) file: {path}");
        if (new FileInfo(full).Length > MaxFileBytes)
            throw new McpException($"File is larger than {MaxFileBytes} bytes: {path}");

        string text;
        try
        {
            text = File.ReadAllText(full);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new McpException($"File could not be read: {path}: {ex.Message}", ex);
        }

        CSharpSyntaxReadResult read = CSharpSyntaxReader.Read(text);
        JsonObject result = new()
        {
            ["path"] = RelativePath(target, full),
            ["lines"] = read.Lines,
            ["parseErrors"] = read.ParseErrors,
            ["declarations"] = new JsonArray([.. read.Declarations.Select(DeclarationToJson)]),
        };
        if (read.InactiveRanges.Count > 0)
        {
            result["inactiveLines"] = new JsonArray([.. read.InactiveRanges.Select(r => (JsonNode)new JsonObject
            {
                ["line"] = r.Line,
                ["endLine"] = r.EndLine,
            })]);
        }

        string json = result.ToJsonString(JsonOptions);
        if (json.Length > MaxResponseChars)
            throw new McpException($"Outline of {path} is larger than {MaxResponseChars} characters.");
        return json;
    }

    /// <summary>이름이 같은 선언을 찾는다.</summary>
    [McpServerTool(Name = "code_find_declarations", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("루트 아래 C#(.cs) 파일에서 이름이 name과 대소문자까지 같은 선언만 찾아 {total, truncated, items} 로 돌려준다. 부분 일치는 하지 않는다. "
        + "items의 항목은 {path, container, kind, name, line, endLine, signature}이며 container는 감싸는 선언의 이름을 바깥부터 '.'로 이은 것(없으면 빈 문자열)이다. "
        + "path로 폴더나 파일을 주면 그 범위만, 생략하면 루트 전체를 찾는다. bin·obj 폴더와 5MiB(5242880바이트)를 넘는 파일은 건너뛴다. "
        + "limit은 돌려줄 항목 수로 생략하면 25, 1보다 작으면 1, 100보다 크면 100이다. total은 찾은 선언 전체 수이고, 항목이 limit이나 응답 50000자 상한으로 잘렸으면 truncated가 true다. "
        + "조건 기호 없이 분석하므로 #if의 꺼진 쪽 선언은 찾지 않는다.")]
    public string FindDeclarations(
        [Description("루트 이름(필수, 대소문자 무시). code_list_roots로 확인")] string? root = null,
        [Description("찾을 선언 이름(필수). 대소문자까지 같은 이름만 찾는다.")] string? name = null,
        [Description("찾을 범위(선택). 루트 기준 상대 경로의 폴더나 .cs 파일. 생략하거나 빈 문자열이면 루트 전체")] string? path = null,
        [Description("돌려줄 항목 수(선택). 생략하면 25, 1보다 작으면 1, 100보다 크면 100")] int? limit = null,
        CancellationToken cancellationToken = default)
    {
        CodeRoot target = FindRoot(root);
        if (string.IsNullOrEmpty(name))
            throw new McpException("name is required.");

        int effectiveLimit = Math.Clamp(limit ?? DefaultLimit, MinLimit, MaxLimit);
        List<string> files = CollectFiles(target, path, cancellationToken);

        int total = 0;
        List<FoundDeclaration> found = [];
        foreach (string file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string? text = TryReadTarget(file);
            if (text is null)
                continue;

            string relative = RelativePath(target, file);
            CSharpSyntaxReadResult read = CSharpSyntaxReader.Read(text);
            Collect(read.Declarations, null, name, relative, effectiveLimit, found, ref total);
        }

        for (int count = found.Count; ; count--)
        {
            string json = new JsonObject
            {
                ["total"] = total,
                ["truncated"] = count < total,
                ["items"] = new JsonArray([.. found.Take(count).Select(FoundToJson)]),
            }.ToJsonString(JsonOptions);
            if (json.Length <= MaxResponseChars || count == 0)
                return json;
        }
    }

    private CodeRoot FindRoot(string? root)
    {
        string names = string.Join(", ", _options.Roots.Select(r => r.Name));
        if (string.IsNullOrEmpty(root))
            throw new McpException($"root is required. Registered roots: {names}");
        return _roots.TryGetValue(root, out CodeRoot? found)
            ? found
            : throw new McpException($"Unknown code root '{root}'. Registered roots: {names}");
    }

    // AgentResourcePath의 메시지에는 받은 경로가 없어 받은 경로를 넣어 다시 던진다
    private static string ResolvePath(CodeRoot root, string path)
    {
        try
        {
            return AgentResourcePath.Resolve(root.Path, AgentResourcePath.Normalize(path), KindName);
        }
        catch (McpException ex)
        {
            throw new McpException($"Invalid path '{path}': {ex.Message}", ex);
        }
    }

    private static string RelativePath(CodeRoot root, string full)
        => Path.GetRelativePath(root.Path, full).Replace('\\', '/');

    private static bool IsTargetFile(string path)
        => string.Equals(Path.GetExtension(path), TargetExtension, StringComparison.OrdinalIgnoreCase);

    // 찾을 범위의 대상 파일을 폴더 안 이름순으로 모은다
    private static List<string> CollectFiles(CodeRoot root, string? path, CancellationToken cancellationToken)
    {
        List<string> files = [];
        if (string.IsNullOrEmpty(path))
        {
            RequireRootFolder(root);
            Walk(root.Path, files, cancellationToken);
            return files;
        }

        string full = ResolvePath(root, path);
        if (File.Exists(full))
        {
            if (!IsTargetFile(full))
                throw new McpException($"Not a C# (.cs) file: {path}");
            files.Add(full);
        }
        else if (Directory.Exists(full))
        {
            Walk(full, files, cancellationToken);
        }
        else
        {
            throw new McpException($"Path was not found: {path}");
        }

        return files;
    }

    private static void RequireRootFolder(CodeRoot root)
    {
        if (!Directory.Exists(root.Path))
            throw new McpException($"The folder of code root '{root.Name}' was not found.");
    }

    private static void Walk(string folder, List<string> files, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        files.AddRange(Directory.EnumerateFiles(folder, "*", ListingOptions)
            .Where(IsTargetFile)
            .Order(StringComparer.Ordinal));
        foreach (string child in Directory.EnumerateDirectories(folder, "*", ListingOptions).Order(StringComparer.Ordinal))
        {
            string name = Path.GetFileName(child);
            if (string.Equals(name, "bin", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "obj", StringComparison.OrdinalIgnoreCase))
                continue;
            Walk(child, files, cancellationToken);
        }
    }

    // 크기 상한을 넘거나 읽을 수 없는 파일은 건너뛴다
    private static string? TryReadTarget(string file)
    {
        try
        {
            return new FileInfo(file).Length > MaxFileBytes ? null : File.ReadAllText(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // container가 null이면 감싸는 선언이 없는 것이다
    private static void Collect(
        IReadOnlyList<CodeDeclaration> declarations,
        string? container,
        string name,
        string path,
        int limit,
        List<FoundDeclaration> found,
        ref int total)
    {
        foreach (CodeDeclaration declaration in declarations)
        {
            if (string.Equals(declaration.Name, name, StringComparison.Ordinal))
            {
                total++;
                if (found.Count < limit)
                    found.Add(new FoundDeclaration(path, container ?? string.Empty, declaration));
            }

            string childContainer = container is null ? declaration.Name : $"{container}.{declaration.Name}";
            Collect(declaration.Members, childContainer, name, path, limit, found, ref total);
        }
    }

    private static JsonNode DeclarationToJson(CodeDeclaration declaration)
    {
        JsonObject result = new()
        {
            ["kind"] = declaration.Kind,
            ["name"] = declaration.Name,
            ["line"] = declaration.Line,
            ["endLine"] = declaration.EndLine,
            ["signature"] = declaration.Signature,
        };
        if (declaration.Members.Count > 0)
            result["members"] = new JsonArray([.. declaration.Members.Select(DeclarationToJson)]);
        return result;
    }

    private static JsonNode FoundToJson(FoundDeclaration found) => new JsonObject
    {
        ["path"] = found.Path,
        ["container"] = found.Container,
        ["kind"] = found.Declaration.Kind,
        ["name"] = found.Declaration.Name,
        ["line"] = found.Declaration.Line,
        ["endLine"] = found.Declaration.EndLine,
        ["signature"] = found.Declaration.Signature,
    };

    private sealed record FoundDeclaration(string Path, string Container, CodeDeclaration Declaration);
}

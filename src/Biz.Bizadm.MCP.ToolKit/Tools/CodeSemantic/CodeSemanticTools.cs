using System.ComponentModel;
using System.Text.Json.Nodes;

using Biz.Bizadm.MCP.ToolKit.CodeSemantic;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;

namespace Biz.Bizadm.MCP.ToolKit.Tools.CodeSemantic;

/// <summary>등록한 솔루션을 Roslyn 작업 공간으로 열어 위치로 정한 C# 심볼을 쓰는 곳을 찾고 심볼 정보를 조회하는 읽기 전용 Tool</summary>
[McpServerToolType]
public sealed class CodeSemanticTools
{
    private readonly CodeSemanticOptions _options;
    private readonly CodeWorkspaceCache _cache;

    /// <summary>DI에 등록한 옵션과 작업 공간 캐시로 Tool을 만든다. <see cref="Microsoft.Extensions.DependencyInjection.CodeSemanticMcpServerBuilderExtensions.WithCodeSemanticTools"/>로 등록해야 한다.</summary>
    /// <param name="services">서비스 공급자</param>
    public CodeSemanticTools(IServiceProvider services)
    {
        _options = services.GetRequiredService<CodeSemanticOptions>();
        _cache = services.GetRequiredService<CodeWorkspaceCache>();
    }

    /// <summary>등록한 의미 분석 루트의 이름과 설명을 조회한다.</summary>
    [McpServerTool(Name = "code_semantic_list_roots", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("등록한 의미 분석 루트의 이름과 설명을 [{name, description}] 배열로 조회한다. 설명이 없으면 description은 null이다. 솔루션 파일 경로와 구성은 돌려주지 않고 작업 공간도 열지 않는다. code_find_references·code_symbol_info의 root 인자로 이름을 쓴다.")]
    public string ListRoots() => new JsonArray([.. _options.Roots.Select(r => (JsonNode)new JsonObject
    {
        ["name"] = r.Name,
        ["description"] = r.Description,
    })]).ToJsonString(CodeSemanticResponse.JsonOptions);

    /// <summary>위치로 정한 C# 심볼을 쓰는 곳을 찾는다.</summary>
    [McpServerTool(Name = "code_find_references", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("루트의 솔루션을 Roslyn으로 열어, path의 .cs 파일 line 줄에서 column 또는 name으로 정한 심볼을 쓰는 곳을 {total, truncated, files, excluded, warnings?} 로 돌려준다. "
        + "같은 이름의 다른 오버로드·다른 형식의 멤버는 섞이지 않는다. 위치는 선언 위치든 쓰는 곳 위치든 같은 심볼이면 결과가 같다. "
        + "column과 name 가운데 정확히 하나를 줘야 한다. column은 1부터 센 열(UTF-16 코드 단위)이고, name은 그 줄에서 이름이 대소문자까지 같은 식별자의 위치로 정한다(같은 심볼이면 열이 가장 앞인 것, 서로 다른 심볼이면 후보 열을 담은 오류). "
        + "files는 path별로 묶은 [{path, references[{line, column, text}]}]이고 path는 루트 폴더(솔루션 파일이 있는 폴더) 기준 상대 경로이며 path의 문자 코드 순, 같은 파일 안에서는 줄·열 순이다. text는 그 줄의 앞뒤 공백을 뗀 글이다. "
        + "루트 밖 파일, 소스 생성기 문서나 bin·obj 폴더 아래 생성 파일의 쓰는 곳은 files에 넣지 않고 excluded {outsideRoot, generated, metadata}에 개수만 알린다. "
        + "total은 files에 넣을 수 있는 쓰는 곳 전체 수이고, limit(생략하면 25, 1보다 작으면 1, 100보다 크면 100)이나 응답 50000자 상한으로 잘렸으면 truncated가 true다. "
        + "warnings는 프로젝트 로딩 실패 메시지와 복원되지 않은 프로젝트(obj/project.assets.json 없음)의 경고가 있을 때만 있다. "
        + "루트의 작업 공간은 처음 부를 때 열며 몇 초 걸릴 수 있다. 열어 둔 작업 공간은 솔루션·프로젝트 파일이나 .cs 파일 목록이 바뀌면 다시 열고 문서 파일이 바뀌면 호출마다 반영한다.")]
    public async Task<string> FindReferences(
        [Description("루트 이름(필수, 대소문자 무시). code_semantic_list_roots로 확인")] string? root = null,
        [Description("루트 폴더 기준 상대 경로의 .cs 파일(필수). '/'를 구분자로 쓴다.")] string? path = null,
        [Description("심볼이 있는 줄(필수, 1부터)")] int? line = null,
        [Description("심볼이 있는 열(1부터, UTF-16 코드 단위). column과 name 가운데 정확히 하나를 준다.")] int? column = null,
        [Description("그 줄에서 심볼을 고를 식별자 이름(대소문자까지 같은 것). column과 name 가운데 정확히 하나를 준다. 빈 문자열이면 주지 않은 것으로 본다.")] string? name = null,
        [Description("돌려줄 쓰는 곳 수(선택, 파일 수가 아님). 생략하면 25, 1보다 작으면 1, 100보다 크면 100")] int? limit = null,
        CancellationToken cancellationToken = default)
    {
        CodeLocationInput input = CodeLocationResolver.Validate(_options, root, path, line, column, name);
        using CodeWorkspaceSnapshot snapshot = await _cache.GetSnapshotAsync(input.Root.Name, cancellationToken).ConfigureAwait(false);
        return await CodeReferenceSearch.FindAsync(snapshot, input, limit, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>위치로 정한 C# 심볼의 종류·표시 문자열·정의 위치·문서 주석 요약을 조회한다.</summary>
    [McpServerTool(Name = "code_symbol_info", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("루트의 솔루션을 Roslyn으로 열어, path의 .cs 파일 line 줄에서 column 또는 name으로 정한 심볼의 정보를 {kind, typeKind?, display, definitions?, summary?, excluded, warnings?}로 돌려준다. "
        + "kind는 심볼 종류(SymbolKind), typeKind는 심볼이 형식일 때만 있는 형식 종류(TypeKind), display는 기본 형식의 표시 문자열이다. "
        + "definitions는 심볼의 소스 정의 위치만 [{path, line, column, text}]로 담고(루트 폴더 기준 상대 경로 path의 문자 코드 순, 같은 파일 안에서는 줄·열 순), "
        + "루트 밖 파일과 소스 생성기 문서나 bin·obj 폴더 아래 생성 파일의 위치는 넣지 않고 excluded {outsideRoot, generated, metadata}에 개수만 알린다. "
        + "string.Trim()처럼 정의가 외부 DLL(메타데이터)에만 있는 심볼이면 definitions와 summary가 없고 excluded.metadata가 그 위치 수다. "
        + "summary는 문서 주석의 summary 요소 글만 cref·name 속성 값을 풀어 공백을 한 칸으로 줄인 문자열이며 문서 주석이 없으면 없다. "
        + "column과 name 가운데 정확히 하나를 줘야 한다. column은 1부터 센 열(UTF-16 코드 단위)이고, name은 그 줄에서 이름이 대소문자까지 같은 식별자의 위치로 정한다(같은 심볼이면 열이 가장 앞인 것, 서로 다른 심볼이면 후보 열을 담은 오류). "
        + "warnings는 프로젝트 로딩 실패 메시지와 복원되지 않은 프로젝트(obj/project.assets.json 없음)의 경고가 있을 때만 있다. 응답이 50000자를 넘으면 줄이지 않고 오류를 돌려준다. "
        + "루트의 작업 공간은 처음 부를 때 열며 몇 초 걸릴 수 있다. 열어 둔 작업 공간은 솔루션·프로젝트 파일이나 .cs 파일 목록이 바뀌면 다시 열고 문서 파일이 바뀌면 호출마다 반영한다.")]
    public async Task<string> SymbolInfo(
        [Description("루트 이름(필수, 대소문자 무시). code_semantic_list_roots로 확인")] string? root = null,
        [Description("루트 폴더 기준 상대 경로의 .cs 파일(필수). '/'를 구분자로 쓴다.")] string? path = null,
        [Description("심볼이 있는 줄(필수, 1부터)")] int? line = null,
        [Description("심볼이 있는 열(1부터, UTF-16 코드 단위). column과 name 가운데 정확히 하나를 준다.")] int? column = null,
        [Description("그 줄에서 심볼을 고를 식별자 이름(대소문자까지 같은 것). column과 name 가운데 정확히 하나를 준다. 빈 문자열이면 주지 않은 것으로 본다.")] string? name = null,
        CancellationToken cancellationToken = default)
    {
        CodeLocationInput input = CodeLocationResolver.Validate(_options, root, path, line, column, name);
        using CodeWorkspaceSnapshot snapshot = await _cache.GetSnapshotAsync(input.Root.Name, cancellationToken).ConfigureAwait(false);
        return await CodeSymbolDescription.DescribeAsync(snapshot, input, cancellationToken).ConfigureAwait(false);
    }
}

namespace Biz.Bizadm.MCP.ToolKit.CodeSemantic;

/// <summary>의미 분석 Tool이 여는 솔루션 또는 프로젝트 파일 하나</summary>
public sealed class CodeSemanticRoot
{
    /// <summary>루트 이름. Tool의 <c>root</c> 인자 값이며 대소문자를 구분하지 않는다.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>열 솔루션(<c>.sln</c>·<c>.slnx</c>) 또는 프로젝트(<c>.csproj</c>) 파일의 완전한 절대 경로. 등록할 때 <see cref="System.IO.Path.GetFullPath(string)"/>로 정리하며 Tool 응답에는 넣지 않는다. 이 파일이 있는 폴더가 루트 폴더다.</summary>
    public string SolutionPath { get; set; } = string.Empty;

    /// <summary>작업 공간을 열 때 MSBuild 속성 <c>Configuration</c>으로 줄 값(선택). null이거나 빈 문자열이면 속성을 주지 않는다.</summary>
    public string? Configuration { get; set; }

    /// <summary>에이전트에게 보일 루트 설명(선택). <c>code_semantic_list_roots</c>에 노출된다.</summary>
    public string? Description { get; set; }
}

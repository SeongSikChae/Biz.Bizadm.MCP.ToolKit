namespace Biz.Bizadm.MCP.ToolKit.CodeAnalysis;

/// <summary>코드 분석 Tool이 읽을 수 있는 루트 폴더 하나</summary>
public sealed class CodeRoot
{
    /// <summary>루트 이름. Tool의 <c>root</c> 인자 값이며 대소문자를 구분하지 않는다.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>루트 폴더의 완전한 절대 경로. 등록할 때 <see cref="System.IO.Path.GetFullPath(string)"/>로 정리하며 Tool 응답에는 넣지 않는다.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>에이전트에게 보일 루트 설명(선택). <c>code_list_roots</c>에 노출된다.</summary>
    public string? Description { get; set; }
}

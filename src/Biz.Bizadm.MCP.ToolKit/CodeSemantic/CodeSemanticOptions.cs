namespace Biz.Bizadm.MCP.ToolKit.CodeSemantic;

/// <summary>의미 분석 Tool 옵션</summary>
public sealed class CodeSemanticOptions
{
    /// <summary>등록할 루트 목록. 1개 이상이어야 하며 기본 루트는 없다.</summary>
    public IList<CodeSemanticRoot> Roots { get; set; } = [];
}

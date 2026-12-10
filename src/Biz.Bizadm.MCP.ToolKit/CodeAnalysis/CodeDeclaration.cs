namespace Biz.Bizadm.MCP.ToolKit.CodeAnalysis;

/// <summary>선언 노드 하나와 그 자식 선언</summary>
internal sealed record CodeDeclaration(
    string Kind,
    string Name,
    int Line,
    int EndLine,
    string Signature,
    IReadOnlyList<CodeDeclaration> Members);

/// <summary>꺼진 <c>#if</c> 구간의 줄 범위(1부터)</summary>
internal readonly record struct CodeLineRange(int Line, int EndLine);

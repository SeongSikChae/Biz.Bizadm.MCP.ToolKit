using Biz.Bizadm.MCP.ToolKit.AgentResource;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Text;
using ModelContextProtocol;

namespace Biz.Bizadm.MCP.ToolKit.CodeSemantic;

/// <summary>열기 전에 검사를 마친 호출 입력</summary>
/// <param name="Root">고른 루트</param>
/// <param name="AbsolutePath"><c>path</c>를 루트 폴더 기준으로 푼 절대 경로</param>
/// <param name="RequestedPath">받은 <c>path</c> 원문</param>
/// <param name="Line">받은 줄(1부터)</param>
/// <param name="Column">받은 열(1부터). <paramref name="Name"/>을 주었으면 null</param>
/// <param name="Name">받은 이름. <paramref name="Column"/>을 주었으면 null</param>
internal sealed record CodeLocationInput(CodeSemanticRoot Root, string AbsolutePath, string RequestedPath, int Line, int? Column, string? Name);

/// <summary>입력이 가리키는 문서 안의 위치와 그 위치의 심볼</summary>
internal sealed record ResolvedCodeLocation(Document Document, int Position, ISymbol Symbol);

/// <summary><c>path</c>·<c>line</c>·<c>column</c>·<c>name</c>에서 위치와 위치의 심볼을 구한다.</summary>
internal static class CodeLocationResolver
{
    private const string KindName = "code root";

    /// <summary>열기가 필요 없는 검사를 한다.</summary>
    /// <exception cref="McpException">입력이 오류 조건에 걸린다.</exception>
    public static CodeLocationInput Validate(CodeSemanticOptions options, string? root, string? path, int? line, int? column, string? name)
    {
        string names = string.Join(", ", options.Roots.Select(r => r.Name));
        if (string.IsNullOrEmpty(root))
            throw new McpException($"root is required. Registered roots: {names}");
        CodeSemanticRoot target = options.Roots.FirstOrDefault(r => string.Equals(r.Name, root, StringComparison.OrdinalIgnoreCase))
            ?? throw new McpException($"Unknown code root '{root}'. Registered roots: {names}");

        if (string.IsNullOrEmpty(path))
            throw new McpException("path is required.");
        string absolute = ResolvePath(Path.GetDirectoryName(target.SolutionPath)!, path);
        if (!CodeSemanticResponse.IsTargetFile(absolute))
            throw new McpException($"Not a C# (.cs) file: {path}");

        if (line is null)
            throw new McpException("line is required.");

        string? givenName = string.IsNullOrEmpty(name) ? null : name;
        if ((column is null) == (givenName is null))
            throw new McpException("Exactly one of column and name is required.");

        return new CodeLocationInput(target, absolute, path, line.Value, column, givenName);
    }

    /// <summary>스냅숏에서 입력의 문서·위치·위치의 심볼을 구한다.</summary>
    /// <exception cref="McpException">입력이 오류 조건에 걸린다.</exception>
    public static async Task<ResolvedCodeLocation> ResolveAsync(CodeWorkspaceSnapshot snapshot, CodeLocationInput input, CancellationToken cancellationToken)
    {
        List<Document> documents = [.. snapshot.Solution.Projects
            .OrderBy(project => project.Name, StringComparer.Ordinal)
            .ThenBy(project => project.FilePath, StringComparer.Ordinal)
            .SelectMany(project => project.Documents)
            .Where(document => string.Equals(document.FilePath, input.AbsolutePath, StringComparison.OrdinalIgnoreCase))];
        if (documents.Count == 0 || !File.Exists(input.AbsolutePath))
            throw new McpException($"File was not found in the workspace: {input.RequestedPath}");

        SourceText firstText = await documents[0].GetTextAsync(cancellationToken).ConfigureAwait(false);
        if (input.Line < 1 || input.Line > firstText.Lines.Count)
            throw new McpException($"line {input.Line} is out of range. The file has {firstText.Lines.Count} lines.");

        TextLine firstLine = firstText.Lines[input.Line - 1];
        if (input.Column is int givenColumn && (givenColumn < 1 || givenColumn > firstLine.Span.Length))
            throw new McpException($"column {givenColumn} is out of range. Line {input.Line} has {firstLine.Span.Length} characters.");

        bool anyCandidate = false;
        foreach (Document document in documents)
        {
            cancellationToken.ThrowIfCancellationRequested();

            SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
            if (input.Line > text.Lines.Count)
                continue;
            TextLine line = text.Lines[input.Line - 1];
            SemanticModel? model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
            if (model is null)
                continue;

            if (input.Column is int column)
            {
                if (column > line.Span.Length)
                    continue;
                int position = line.Start + column - 1;
                ISymbol? symbol = await SymbolFinder.FindSymbolAtPositionAsync(model, position, snapshot.Workspace, cancellationToken).ConfigureAwait(false);
                if (symbol is not null)
                    return new ResolvedCodeLocation(document, position, symbol);
                continue;
            }

            SyntaxNode? root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            if (root is null)
                continue;
            List<SyntaxToken> candidates = [.. root.DescendantTokens(line.Span)
                .Where(token => token.IsKind(SyntaxKind.IdentifierToken)
                    && line.Span.Contains(token.SpanStart)
                    && string.Equals(token.ValueText, input.Name, StringComparison.Ordinal))];
            if (candidates.Count == 0)
                continue;
            anyCandidate = true;

            List<(int Column, ISymbol Symbol)> resolved = [];
            foreach (SyntaxToken candidate in candidates)
            {
                ISymbol? symbol = await SymbolFinder.FindSymbolAtPositionAsync(model, candidate.SpanStart, snapshot.Workspace, cancellationToken).ConfigureAwait(false);
                if (symbol is not null)
                    resolved.Add((candidate.SpanStart - line.Start + 1, symbol));
            }

            if (resolved.Count == 0)
                continue;
            if (resolved.Select(item => item.Symbol).Distinct(SymbolEqualityComparer.Default).Count() > 1)
            {
                throw new McpException($"name '{input.Name}' on line {input.Line} refers to different symbols. Candidate columns: "
                    + string.Join(", ", resolved.Select(item => item.Column)));
            }

            return new ResolvedCodeLocation(document, line.Start + resolved[0].Column - 1, resolved[0].Symbol);
        }

        if (input.Name is not null && !anyCandidate)
            throw new McpException($"No identifier named '{input.Name}' was found on line {input.Line}.");
        throw new McpException(input.Column is int missingColumn
            ? $"No symbol was found at line {input.Line}, column {missingColumn}."
            : $"No symbol was found for name '{input.Name}' on line {input.Line}.");
    }

    // AgentResourcePath의 메시지에는 받은 경로가 없어 받은 경로를 넣어 다시 던진다
    private static string ResolvePath(string rootFolder, string path)
    {
        try
        {
            return AgentResourcePath.Resolve(rootFolder, AgentResourcePath.Normalize(path), KindName);
        }
        catch (McpException ex)
        {
            throw new McpException($"Invalid path '{path}': {ex.Message}", ex);
        }
    }
}

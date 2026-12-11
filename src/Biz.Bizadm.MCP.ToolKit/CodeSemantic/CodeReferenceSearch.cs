using System.Text.Json.Nodes;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Text;

namespace Biz.Bizadm.MCP.ToolKit.CodeSemantic;

/// <summary>스냅숏 하나로 <c>code_find_references</c> 응답을 만든다. 응답은 스냅숏의 문서 글로 만들고, <c>path</c> 파일이 디스크에 있는지만 위치를 풀 때 한 번 본다.</summary>
internal static class CodeReferenceSearch
{
    /// <summary>입력이 가리키는 심볼을 쓰는 곳을 찾아 응답 문자열을 만든다.</summary>
    /// <param name="snapshot">이 호출이 쓰는 스냅숏</param>
    /// <param name="input">열기 전 검사를 마친 입력</param>
    /// <param name="limit">돌려줄 쓰는 곳 수. 없으면 기본값, 범위 밖이면 가까운 끝으로 맞춘다.</param>
    /// <param name="cancellationToken">요청 취소</param>
    public static async Task<string> FindAsync(CodeWorkspaceSnapshot snapshot, CodeLocationInput input, int? limit, CancellationToken cancellationToken)
    {
        ResolvedCodeLocation location = await CodeLocationResolver.ResolveAsync(snapshot, input, cancellationToken).ConfigureAwait(false);
        IEnumerable<ReferencedSymbol> references = await SymbolFinder.FindReferencesAsync(location.Symbol, snapshot.Solution, cancellationToken).ConfigureAwait(false);

        // 같은 파일(대소문자 무시)·줄·열은 하나로 센다. 이 거름은 위치를 가르고 세기 전에 한다.
        Dictionary<string, HashSet<(int Line, int Column)>> seen = new(StringComparer.OrdinalIgnoreCase);
        List<FoundReference> included = [];
        int outsideRoot = 0;
        int generated = 0;
        foreach (ReferencedSymbol referenced in references)
        {
            foreach (ReferenceLocation reference in referenced.Locations)
            {
                cancellationToken.ThrowIfCancellationRequested();

                Location source = reference.Location;
                if (!source.IsInSource || source.SourceTree is null)
                    continue;

                string filePath = source.SourceTree.FilePath;
                LinePosition start = source.GetLineSpan().StartLinePosition;
                if (!seen.TryGetValue(filePath, out HashSet<(int Line, int Column)>? positions))
                {
                    positions = [];
                    seen[filePath] = positions;
                }

                if (!positions.Add((start.Line, start.Character)))
                    continue;

                switch (CodeLocationClassifier.Classify(snapshot, filePath, reference.Document is SourceGeneratedDocument))
                {
                    case CodeLocationKind.Generated:
                        generated++;
                        break;
                    case CodeLocationKind.OutsideRoot:
                        outsideRoot++;
                        break;
                    default:
                        SourceText text = source.SourceTree.GetText(cancellationToken);
                        string lineText = start.Line < text.Lines.Count ? text.Lines[start.Line].ToString().Trim() : string.Empty;
                        included.Add(new FoundReference(Path.GetRelativePath(snapshot.RootFolder, filePath).Replace('\\', '/'), start.Line + 1, start.Character + 1, lineText));
                        break;
                }
            }
        }

        included.Sort(static (a, b) =>
        {
            int byPath = string.CompareOrdinal(a.Path, b.Path);
            if (byPath != 0)
                return byPath;
            return a.Line != b.Line ? a.Line.CompareTo(b.Line) : a.Column.CompareTo(b.Column);
        });

        int effectiveLimit = Math.Clamp(limit ?? CodeSemanticResponse.DefaultLimit, CodeSemanticResponse.MinLimit, CodeSemanticResponse.MaxLimit);
        int candidates = Math.Min(effectiveLimit, included.Count);
        for (int count = candidates; ; count--)
        {
            string json = Build(snapshot, included, count, outsideRoot, generated);
            if (json.Length <= CodeSemanticResponse.MaxChars || count == 0)
                return json;
        }
    }

    private static string Build(CodeWorkspaceSnapshot snapshot, List<FoundReference> included, int count, int outsideRoot, int generated)
    {
        JsonArray files = [];
        JsonArray? currentReferences = null;
        string? currentPath = null;
        for (int index = 0; index < count; index++)
        {
            FoundReference found = included[index];
            if (currentReferences is null || !string.Equals(currentPath, found.Path, StringComparison.Ordinal))
            {
                currentPath = found.Path;
                currentReferences = [];
                files.Add(new JsonObject
                {
                    ["path"] = found.Path,
                    ["references"] = currentReferences,
                });
            }

            currentReferences.Add(new JsonObject
            {
                ["line"] = found.Line,
                ["column"] = found.Column,
                ["text"] = found.Text,
            });
        }

        JsonObject result = new()
        {
            ["total"] = included.Count,
            ["truncated"] = count < included.Count,
            ["files"] = files,
            ["excluded"] = CodeSemanticResponse.Excluded(outsideRoot, generated, 0),
        };
        if (snapshot.Warnings.Count > 0)
            result["warnings"] = new JsonArray([.. snapshot.Warnings.Select(warning => (JsonNode)JsonValue.Create(warning)!)]);
        return result.ToJsonString(CodeSemanticResponse.JsonOptions);
    }

    private sealed record FoundReference(string Path, int Line, int Column, string Text);
}

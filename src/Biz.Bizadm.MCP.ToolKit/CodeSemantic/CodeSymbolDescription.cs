using System.Text;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using ModelContextProtocol;

namespace Biz.Bizadm.MCP.ToolKit.CodeSemantic;

/// <summary>스냅숏 하나로 <c>code_symbol_info</c> 응답을 만든다. 응답은 스냅숏의 문서 글로 만들고, <c>path</c> 파일이 디스크에 있는지만 위치를 풀 때 한 번 본다.</summary>
internal static class CodeSymbolDescription
{
    /// <summary>입력이 가리키는 심볼의 정보를 응답 문자열로 만든다.</summary>
    /// <param name="snapshot">이 호출이 쓰는 스냅숏</param>
    /// <param name="input">열기 전 검사를 마친 입력</param>
    /// <param name="cancellationToken">요청 취소</param>
    /// <exception cref="McpException">입력이 오류 조건에 걸리거나 응답 글자 수가 상한을 넘는다.</exception>
    public static async Task<string> DescribeAsync(CodeWorkspaceSnapshot snapshot, CodeLocationInput input, CancellationToken cancellationToken)
    {
        ResolvedCodeLocation location = await CodeLocationResolver.ResolveAsync(snapshot, input, cancellationToken).ConfigureAwait(false);
        ISymbol symbol = location.Symbol;

        List<FoundDefinition> definitions = [];
        int outsideRoot = 0;
        int generated = 0;
        int metadata = 0;
        foreach (Location source in symbol.Locations)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (source.IsInMetadata)
            {
                metadata++;
                continue;
            }

            if (!source.IsInSource || source.SourceTree is null)
                continue;

            string filePath = source.SourceTree.FilePath;
            bool inSourceGeneratedDocument = snapshot.Solution.GetDocument(source.SourceTree) is SourceGeneratedDocument;
            switch (CodeLocationClassifier.Classify(snapshot, filePath, inSourceGeneratedDocument))
            {
                case CodeLocationKind.Generated:
                    generated++;
                    break;
                case CodeLocationKind.OutsideRoot:
                    outsideRoot++;
                    break;
                default:
                    LinePosition start = source.GetLineSpan().StartLinePosition;
                    SourceText text = source.SourceTree.GetText(cancellationToken);
                    string lineText = start.Line < text.Lines.Count ? text.Lines[start.Line].ToString().Trim() : string.Empty;
                    definitions.Add(new FoundDefinition(Path.GetRelativePath(snapshot.RootFolder, filePath).Replace('\\', '/'), start.Line + 1, start.Character + 1, lineText));
                    break;
            }
        }

        definitions.Sort(static (a, b) =>
        {
            int byPath = string.CompareOrdinal(a.Path, b.Path);
            if (byPath != 0)
                return byPath;
            return a.Line != b.Line ? a.Line.CompareTo(b.Line) : a.Column.CompareTo(b.Column);
        });

        bool externalSymbol = symbol.Locations.Length > 0 && metadata == symbol.Locations.Length;

        JsonObject result = new() { ["kind"] = symbol.Kind.ToString() };
        if (symbol is ITypeSymbol typeSymbol)
            result["typeKind"] = typeSymbol.TypeKind.ToString();
        result["display"] = symbol.ToDisplayString();

        if (!externalSymbol)
        {
            result["definitions"] = new JsonArray([.. definitions.Select(definition => (JsonNode)new JsonObject
            {
                ["path"] = definition.Path,
                ["line"] = definition.Line,
                ["column"] = definition.Column,
                ["text"] = definition.Text,
            })]);

            string? summary = ReadSummary(symbol, cancellationToken);
            if (summary is not null)
                result["summary"] = summary;
        }

        result["excluded"] = CodeSemanticResponse.Excluded(outsideRoot, generated, metadata);
        if (snapshot.Warnings.Count > 0)
            result["warnings"] = new JsonArray([.. snapshot.Warnings.Select(warning => (JsonNode)JsonValue.Create(warning)!)]);

        string json = result.ToJsonString(CodeSemanticResponse.JsonOptions);
        if (json.Length > CodeSemanticResponse.MaxChars)
            throw new McpException($"The symbol information for line {input.Line} exceeds the response limit of {CodeSemanticResponse.MaxChars} characters.");
        return json;
    }

    // summary 요소가 없거나 글이 비었거나 XML로 읽을 수 없으면 null이다.
    private static string? ReadSummary(ISymbol symbol, CancellationToken cancellationToken)
    {
        string xml = symbol.GetDocumentationCommentXml(cancellationToken: cancellationToken) ?? string.Empty;
        if (xml.Length == 0)
            return null;

        XDocument document;
        try
        {
            XmlReaderSettings settings = new() { DtdProcessing = DtdProcessing.Prohibit };
            using StringReader reader = new(xml);
            using XmlReader xmlReader = XmlReader.Create(reader, settings);
            document = XDocument.Load(xmlReader, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException)
        {
            return null;
        }

        XElement? summary = document.Root?.Elements("summary").FirstOrDefault();
        if (summary is null)
            return null;

        StringBuilder flattened = new();
        Flatten(summary, flattened);
        string collapsed = CollapseWhitespace(flattened.ToString());
        return collapsed.Length == 0 ? null : collapsed;
    }

    private static void Flatten(XElement element, StringBuilder builder)
    {
        foreach (XNode node in element.Nodes())
        {
            switch (node)
            {
                case XText text:
                    builder.Append(text.Value);
                    break;
                case XElement child:
                    string? reference = child.Attribute("cref")?.Value ?? child.Attribute("name")?.Value;
                    if (reference is not null)
                        builder.Append(reference);
                    else
                        Flatten(child, builder);
                    break;
            }
        }
    }

    private static string CollapseWhitespace(string value)
    {
        StringBuilder builder = new(value.Length);
        bool pendingSpace = false;
        foreach (char c in value)
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
                builder.Append(' ');
            pendingSpace = false;
            builder.Append(c);
        }

        return builder.ToString();
    }

    private sealed record FoundDefinition(string Path, int Line, int Column, string Text);
}

using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Biz.Bizadm.MCP.ToolKit.CodeAnalysis;

/// <summary>C# 글 한 편을 구문 분석한 결과</summary>
internal sealed record CSharpSyntaxReadResult(
    int Lines,
    int ParseErrors,
    IReadOnlyList<CodeDeclaration> Declarations,
    IReadOnlyList<CodeLineRange> InactiveRanges);

/// <summary>C# 글 한 편을 조건 기호 없이 한 번 구문 분석해 선언 트리와 꺼진 <c>#if</c> 구간을 얻는다.</summary>
internal static class CSharpSyntaxReader
{
    public static CSharpSyntaxReadResult Read(string text)
    {
        SyntaxTree tree = CSharpSyntaxTree.ParseText(text, CSharpParseOptions.Default);
        SyntaxNode root = tree.GetRoot();

        int errors = tree.GetDiagnostics().Count(d => d.Severity == DiagnosticSeverity.Error);
        List<CodeLineRange> inactive = [];
        foreach (SyntaxTrivia trivia in root.DescendantTrivia())
        {
            if (!trivia.IsKind(SyntaxKind.DisabledTextTrivia))
                continue;
            FileLinePositionSpan span = tree.GetLineSpan(trivia.Span);
            inactive.Add(new CodeLineRange(span.StartLinePosition.Line + 1, span.EndLinePosition.Line));
        }

        return new CSharpSyntaxReadResult(tree.GetText().Lines.Count, errors, BuildChildren(tree, text, root), inactive);
    }

    private static List<CodeDeclaration> BuildChildren(SyntaxTree tree, string text, SyntaxNode parent)
    {
        List<CodeDeclaration> children = [];
        foreach (SyntaxNode child in parent.ChildNodes())
        {
            if (child is not MemberDeclarationSyntax member || member is GlobalStatementSyntax or IncompleteMemberSyntax)
                continue;

            FileLinePositionSpan span = tree.GetLineSpan(member.Span);
            children.Add(new CodeDeclaration(
                member.Kind().ToString(),
                NameOf(member),
                span.StartLinePosition.Line + 1,
                span.EndLinePosition.Line + 1,
                SignatureOf(text, member),
                BuildChildren(tree, text, member)));
        }

        return children;
    }

    private static string NameOf(MemberDeclarationSyntax member) => member switch
    {
        BaseNamespaceDeclarationSyntax ns => ns.Name.ToString(),
        BaseFieldDeclarationSyntax field => field.Declaration.Variables.FirstOrDefault()?.Identifier.ValueText ?? string.Empty,
        BaseTypeDeclarationSyntax type => type.Identifier.ValueText,
        DelegateDeclarationSyntax delegateDeclaration => delegateDeclaration.Identifier.ValueText,
        EnumMemberDeclarationSyntax enumMember => enumMember.Identifier.ValueText,
        MethodDeclarationSyntax method => method.Identifier.ValueText,
        ConstructorDeclarationSyntax constructor => constructor.Identifier.ValueText,
        DestructorDeclarationSyntax destructor => destructor.Identifier.ValueText,
        PropertyDeclarationSyntax property => property.Identifier.ValueText,
        EventDeclarationSyntax eventDeclaration => eventDeclaration.Identifier.ValueText,
        OperatorDeclarationSyntax operatorDeclaration => $"operator {operatorDeclaration.OperatorToken.ValueText}",
        ConversionOperatorDeclarationSyntax conversion => $"operator {conversion.Type}",
        IndexerDeclarationSyntax => "this",
        _ => string.Empty,
    };

    private static string SignatureOf(string text, MemberDeclarationSyntax member)
    {
        SyntaxList<AttributeListSyntax> attributes = member.AttributeLists;
        int start = attributes.Count > 0
            ? attributes[^1].GetLastToken().GetNextToken().SpanStart
            : member.GetFirstToken().SpanStart;

        int end = member.Span.End;
        foreach (int boundary in Boundaries(member))
        {
            if (boundary < end)
                end = boundary;
        }

        if (end < start)
            end = member.Span.End;
        return Collapse(text.AsSpan(start, end - start));
    }

    private static IEnumerable<int> Boundaries(MemberDeclarationSyntax member)
    {
        switch (member)
        {
            case BaseMethodDeclarationSyntax method:
                if (method.Body is not null)
                    yield return method.Body.SpanStart;
                if (method.ExpressionBody is not null)
                    yield return method.ExpressionBody.SpanStart;
                if (!method.SemicolonToken.IsKind(SyntaxKind.None))
                    yield return method.SemicolonToken.SpanStart;
                break;
            case PropertyDeclarationSyntax property:
                if (property.AccessorList is not null)
                    yield return property.AccessorList.SpanStart;
                if (property.ExpressionBody is not null)
                    yield return property.ExpressionBody.SpanStart;
                if (!property.SemicolonToken.IsKind(SyntaxKind.None))
                    yield return property.SemicolonToken.SpanStart;
                break;
            case IndexerDeclarationSyntax indexer:
                if (indexer.AccessorList is not null)
                    yield return indexer.AccessorList.SpanStart;
                if (indexer.ExpressionBody is not null)
                    yield return indexer.ExpressionBody.SpanStart;
                if (!indexer.SemicolonToken.IsKind(SyntaxKind.None))
                    yield return indexer.SemicolonToken.SpanStart;
                break;
            case EventDeclarationSyntax eventDeclaration:
                if (eventDeclaration.AccessorList is not null)
                    yield return eventDeclaration.AccessorList.SpanStart;
                if (!eventDeclaration.SemicolonToken.IsKind(SyntaxKind.None))
                    yield return eventDeclaration.SemicolonToken.SpanStart;
                break;
            case BaseFieldDeclarationSyntax field:
                if (field.Declaration.Variables.FirstOrDefault()?.Initializer is { } initializer)
                    yield return initializer.SpanStart;
                if (!field.SemicolonToken.IsKind(SyntaxKind.None))
                    yield return field.SemicolonToken.SpanStart;
                break;
            case BaseTypeDeclarationSyntax type:
                if (!type.OpenBraceToken.IsKind(SyntaxKind.None))
                    yield return type.OpenBraceToken.SpanStart;
                if (!type.SemicolonToken.IsKind(SyntaxKind.None))
                    yield return type.SemicolonToken.SpanStart;
                break;
            case DelegateDeclarationSyntax delegateDeclaration:
                if (!delegateDeclaration.SemicolonToken.IsKind(SyntaxKind.None))
                    yield return delegateDeclaration.SemicolonToken.SpanStart;
                break;
            case NamespaceDeclarationSyntax ns:
                if (!ns.OpenBraceToken.IsKind(SyntaxKind.None))
                    yield return ns.OpenBraceToken.SpanStart;
                if (!ns.SemicolonToken.IsKind(SyntaxKind.None))
                    yield return ns.SemicolonToken.SpanStart;
                break;
            case FileScopedNamespaceDeclarationSyntax fileScoped:
                if (!fileScoped.SemicolonToken.IsKind(SyntaxKind.None))
                    yield return fileScoped.SemicolonToken.SpanStart;
                break;
        }
    }

    // 공백 문자가 이어진 곳을 한 칸으로 바꾸고 앞뒤 공백을 뗀다
    private static string Collapse(ReadOnlySpan<char> source)
    {
        StringBuilder builder = new(source.Length);
        bool pendingSpace = false;
        foreach (char c in source)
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
}

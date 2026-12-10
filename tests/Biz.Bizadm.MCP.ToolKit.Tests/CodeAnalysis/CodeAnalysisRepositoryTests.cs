using System.Text.Json.Nodes;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ModelContextProtocol;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeAnalysis;

[TestClass]
public sealed class CodeAnalysisRepositoryTests
{
    private static string? FindRepositoryRoot()
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Biz.Bizadm.MCP.ToolKit.slnx")))
                return folder.FullName;
        }

        return null;
    }

    [TestMethod]
    public void Outline_DeclarationCountMatchesTree_ForEveryRepositoryFile()
    {
        string? repository = FindRepositoryRoot();
        if (repository is null)
        {
            Assert.Inconclusive("Repository root was not found.");
            return;
        }

        var tool = CodeAnalysisTestSupport.CreateTool(("repository", repository, null));
        List<string> mismatches = [];
        int checkedFiles = 0;
        foreach (string file in Directory.EnumerateFiles(repository, "*.cs", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(repository, file).Replace('\\', '/');
            if (relative.Split('/').Any(segment => segment is "bin" or "obj"))
                continue;

            checkedFiles++;
            int expected = CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot().DescendantNodes()
                .Count(n => n is MemberDeclarationSyntax and not (GlobalStatementSyntax or IncompleteMemberSyntax));
            try
            {
                JsonObject outline = CodeAnalysisTestSupport.Parse(tool.Outline("repository", relative)).AsObject();
                int actual = CodeAnalysisTestSupport.CountDeclarations(outline["declarations"]!.AsArray());
                if (actual != expected)
                    mismatches.Add($"{relative}: outline {actual}, tree {expected}");
            }
            catch (McpException ex)
            {
                mismatches.Add($"{relative}: {ex.Message}");
            }
        }

        Assert.IsGreaterThanOrEqualTo(1, checkedFiles);
        Assert.IsEmpty(mismatches, string.Join("; ", mismatches));
    }
}

using System.Text.Json.Nodes;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.MSBuild;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeSemantic;

[TestClass]
public sealed class CodeFindReferencesExclusionTests
{
    private static async Task<(JsonNode Response, int SourceGenerated)> FindPocoAsync()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteExcl(area);
        int sourceGenerated = await CountSourceGeneratedReferencesAsync(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("excl", "Excl.slnx"));
        JsonNode response = await server.FindAsync("excl", "Lib/Models.cs", 3, 14, limit: 100);
        return (response, sourceGenerated);
    }

    // 같은 솔루션을 따로 열어 Poco의 쓰는 곳 가운데 소스 생성기 문서의 위치 수를 센다
    private static async Task<int> CountSourceGeneratedReferencesAsync(SemanticWorkArea area)
    {
        using MSBuildWorkspace workspace = MSBuildWorkspace.Create();
        Solution solution = await workspace.OpenSolutionAsync(area.FullPath("Excl.slnx"));
        Document models = solution.Projects.SelectMany(p => p.Documents).First(d => d.FilePath!.EndsWith("Models.cs", StringComparison.OrdinalIgnoreCase));
        SemanticModel model = (await models.GetSemanticModelAsync())!;
        ISymbol poco = model.GetDeclaredSymbol((await models.GetSyntaxRootAsync())!.DescendantNodes()
            .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>().First())!;
        IEnumerable<ReferencedSymbol> references = await SymbolFinder.FindReferencesAsync(poco, solution);
        return references.SelectMany(r => r.Locations).Count(l => l.Document is SourceGeneratedDocument);
    }

    [TestMethod]
    public async Task Find_ExcludesOutsideRootGeneratedAndBinObj()
    {
        (JsonNode response, int sourceGenerated) = await FindPocoAsync();

        Assert.IsGreaterThanOrEqualTo(1, sourceGenerated);
        Assert.AreEqual("Lib/Ctx.cs, Lib/Use.cs, Lib/src/bin/Helper.cs", SemanticAssert.FilesText(response));
        Assert.AreEqual(5, response["total"]!.GetValue<int>());
        Assert.AreEqual(4, response["excluded"]!["outsideRoot"]!.GetValue<int>());
        Assert.AreEqual(4 + sourceGenerated, response["excluded"]!["generated"]!.GetValue<int>());
        Assert.AreEqual(0, response["excluded"]!["metadata"]!.GetValue<int>());
    }

    [TestMethod]
    public async Task Find_ObjOfProjectOutsideRoot_CountsAsGeneratedNotOutsideRoot()
    {
        (JsonNode response, int sourceGenerated) = await FindPocoAsync();

        Assert.AreEqual(4, response["excluded"]!["outsideRoot"]!.GetValue<int>());
        Assert.AreEqual(2, response["excluded"]!["generated"]!.GetValue<int>() - 2 - sourceGenerated);
    }

    [TestMethod]
    public async Task Find_FileUnderNestedBinFolder_IsIncluded()
    {
        (JsonNode response, _) = await FindPocoAsync();

        JsonNode helper = response["files"]!.AsArray().Single(f => f!["path"]!.GetValue<string>() == "Lib/src/bin/Helper.cs")!;
        CollectionAssert.AreEqual(new[] { "5:19", "5:38" },
            helper["references"]!.AsArray().Select(r => $"{r!["line"]}:{r["column"]}").ToArray());
    }
}

using System.Text.Json.Nodes;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.MSBuild;
using ModelContextProtocol;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeSemantic;

[TestClass]
public sealed class CodeSymbolInfoTests
{
    private static readonly string[] CharLimitForms = ["50000", "50,000"];

    [TestMethod]
    public async Task Info_SourceMethodAndType_MatchDefinition()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteAndRestoreBasic(area);
        using SemanticServer server = area.StartServer(CodeSemanticFixtures.MainRoot);

        JsonNode target = await server.InfoAsync("main", "Lib/Api.cs", 12, 23);
        JsonNode api = await server.InfoAsync("main", "Lib/Api.cs", 6, 21);
        JsonNode unused = await server.InfoAsync("main", "Lib/Api.cs", 16, 23);

        SemanticAssert.AreSame(CodeSemanticFixtures.ExpectedTargetInfo(), target);
        Assert.IsFalse(target.AsObject().ContainsKey("typeKind"));
        SemanticAssert.AreSame(SemanticAssert.Parse("""
            {"kind":"NamedType","typeKind":"Class","display":"Fx.Lib.Api","definitions":[
              {"path":"Lib/Api.cs","line":6,"column":21,"text":"public static class Api"}],
             "summary":"Entry points.",
             "excluded":{"outsideRoot":0,"generated":0,"metadata":0}}
            """), api);
        Assert.AreEqual("Method", unused["kind"]!.GetValue<string>());
        Assert.AreEqual("Fx.Lib.Api.Unused()", unused["display"]!.GetValue<string>());
        JsonArray definitions = unused["definitions"]!.AsArray();
        Assert.AreEqual(1, definitions.Count);
        Assert.AreEqual(16, definitions[0]!["line"]!.GetValue<int>());
        Assert.AreEqual(23, definitions[0]!["column"]!.GetValue<int>());
        Assert.IsFalse(unused.AsObject().ContainsKey("summary"));
    }

    [TestMethod]
    public async Task Info_PartialTypeAcrossFiles_ListsOnlyKeptDefinitions()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteExcl(area);
        int sourceGenerated = await CountSourceGeneratedLocationsOfCtxAsync(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("excl", "Excl.slnx"));

        JsonNode response = await server.InfoAsync("excl", "Lib/Ctx.cs", 6, 22);

        Assert.IsGreaterThanOrEqualTo(1, sourceGenerated);
        Assert.AreEqual("NamedType", response["kind"]!.GetValue<string>());
        Assert.AreEqual("Class", response["typeKind"]!.GetValue<string>());
        Assert.AreEqual("Fx.Excl.Ctx", response["display"]!.GetValue<string>());
        SemanticAssert.AreSame(SemanticAssert.Parse("""
            [{"path":"Lib/Ctx.Extra.cs","line":3,"column":22,"text":"public partial class Ctx"},
             {"path":"Lib/Ctx.cs","line":6,"column":22,"text":"public partial class Ctx : JsonSerializerContext"}]
            """), response["definitions"]!);
        Assert.AreEqual(1, response["excluded"]!["outsideRoot"]!.GetValue<int>());
        Assert.AreEqual(1 + sourceGenerated, response["excluded"]!["generated"]!.GetValue<int>());
        Assert.AreEqual(0, response["excluded"]!["metadata"]!.GetValue<int>());
        Assert.IsFalse(response.AsObject().ContainsKey("summary"));
    }

    // 같은 솔루션을 따로 열어 Ctx의 Locations 가운데 소스 생성기 문서의 위치 수를 센다
    private static async Task<int> CountSourceGeneratedLocationsOfCtxAsync(SemanticWorkArea area)
    {
        using MSBuildWorkspace workspace = MSBuildWorkspace.Create();
        Solution solution = await workspace.OpenSolutionAsync(area.FullPath("Excl.slnx"));
        Document ctx = solution.Projects.SelectMany(p => p.Documents).First(d => d.FilePath!.EndsWith("Ctx.cs", StringComparison.OrdinalIgnoreCase)
            && !d.FilePath.EndsWith("Ctx.Extra.cs", StringComparison.OrdinalIgnoreCase));
        SemanticModel model = (await ctx.GetSemanticModelAsync())!;
        ClassDeclarationSyntax declaration = (await ctx.GetSyntaxRootAsync())!.DescendantNodes().OfType<ClassDeclarationSyntax>().First(c => c.Identifier.ValueText == "Ctx");
        ISymbol symbol = model.GetDeclaredSymbol(declaration)!;
        return symbol.Locations.Count(l => l.IsInSource && solution.GetDocument(l.SourceTree) is SourceGeneratedDocument);
    }

    // 같은 솔루션을 따로 열어 string.Trim()의 Locations 가운데 외부 DLL 위치 수를 센다
    private static async Task<int> CountTrimMetadataLocationsAsync(SemanticWorkArea area)
    {
        using MSBuildWorkspace workspace = MSBuildWorkspace.Create();
        Solution solution = await workspace.OpenSolutionAsync(area.FullPath("Basic.slnx"));
        Document use = solution.Projects.SelectMany(p => p.Documents).First(d => d.FilePath!.EndsWith("Use.cs", StringComparison.OrdinalIgnoreCase));
        SemanticModel model = (await use.GetSemanticModelAsync())!;
        InvocationExpressionSyntax invocation = (await use.GetSyntaxRootAsync())!.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .First(i => i.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Trim" });
        ISymbol symbol = model.GetSymbolInfo(invocation).Symbol!;
        return symbol.Locations.Count(l => l.IsInMetadata);
    }

    [TestMethod]
    public async Task Info_ExternalDllSymbol_CountsMetadataLocations()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteAndRestoreBasic(area);
        int expectedMetadata = await CountTrimMetadataLocationsAsync(area);
        using SemanticServer server = area.StartServer(CodeSemanticFixtures.MainRoot);
        (int line, int column) = area.Locate("Lib/Use.cs", ".Trim()", 1, 1);

        JsonNode response = await server.InfoAsync("main", "Lib/Use.cs", line, column);

        Assert.AreEqual(14, line);
        Assert.IsGreaterThanOrEqualTo(1, expectedMetadata);
        Assert.AreEqual(expectedMetadata, response["excluded"]!["metadata"]!.GetValue<int>());
        Assert.AreEqual(0, response["excluded"]!["outsideRoot"]!.GetValue<int>());
        Assert.AreEqual(0, response["excluded"]!["generated"]!.GetValue<int>());
    }

    [TestMethod]
    public async Task Info_ExternalDllSymbol_OmitsDefinitionsAndSummary()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteAndRestoreBasic(area);
        using SemanticServer server = area.StartServer(CodeSemanticFixtures.MainRoot);
        (int line, int column) = area.Locate("Lib/Use.cs", ".Trim()", 1, 1);

        JsonNode response = await server.InfoAsync("main", "Lib/Use.cs", line, column);

        Assert.AreEqual("Method", response["kind"]!.GetValue<string>());
        Assert.AreEqual("string.Trim()", response["display"]!.GetValue<string>());
        Assert.IsFalse(response.AsObject().ContainsKey("definitions"));
        Assert.IsFalse(response.AsObject().ContainsKey("summary"));
    }

    [TestMethod]
    public async Task Info_ResponseOver50000Chars_Throws()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteDoc(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("doc", "Doc.slnx"));
        (int line, int column) = area.Locate("D/Big.cs", "class Big", 1, 6);

        McpException error = await Assert.ThrowsExactlyAsync<McpException>(() => server.InfoAsync("doc", "D/Big.cs", line, column));

        Assert.AreEqual(125, line);
        StringAssert.Contains(error.Message, "125");
        Assert.IsTrue(CharLimitForms.Any(form => error.Message.Contains(form, StringComparison.Ordinal)), error.Message);
    }

    [TestMethod]
    public async Task Info_SummaryWhitespaceAndElementsAreFlattened()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteDoc(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("doc", "Doc.slnx"));
        (int line, int column) = area.Locate("D/Small.cs", "M(int p)");

        JsonNode response = await server.InfoAsync("doc", "D/Small.cs", line, column);

        Assert.AreEqual("Uses x, p and T:System.String.", response["summary"]!.GetValue<string>());
    }

    [TestMethod]
    public async Task Info_MalformedDocComment_OmitsSummaryAndKeepsRest()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteDoc(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("doc", "Doc.slnx"));
        (int line, int column) = area.Locate("D/Broken.cs", "Less(int a");

        JsonNode response = await server.InfoAsync("doc", "D/Broken.cs", line, column);

        Assert.AreEqual((6, 24), (line, column));
        Assert.AreEqual("Method", response["kind"]!.GetValue<string>());
        Assert.AreEqual("Fx.Doc.Broken.Less(int, int)", response["display"]!.GetValue<string>());
        JsonArray definitions = response["definitions"]!.AsArray();
        Assert.AreEqual(1, definitions.Count);
        Assert.AreEqual(6, definitions[0]!["line"]!.GetValue<int>());
        Assert.AreEqual(24, definitions[0]!["column"]!.GetValue<int>());
        Assert.IsFalse(response.AsObject().ContainsKey("summary"));
    }

    [TestMethod]
    public async Task CaseDifferentSolutionPaths_ResponsePathsFollowFilePath()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Inconclusive("Case-only path differences are checked on Windows only.");

        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteCase(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("case", "Case.slnx"));

        JsonNode find = await server.FindAsync("case", "Proj/Sub/Thing.cs", 5, 23);
        JsonNode info = await server.InfoAsync("case", "Proj/Sub/Thing.cs", 5, 23);

        JsonArray files = find["files"]!.AsArray();
        Assert.AreEqual(1, files.Count);
        Assert.AreEqual("proj/Caller.cs", files[0]!["path"]!.GetValue<string>());
        JsonArray definitions = info["definitions"]!.AsArray();
        Assert.AreEqual(1, definitions.Count);
        Assert.AreEqual("proj/Sub/Thing.cs", definitions[0]!["path"]!.GetValue<string>());
    }
}

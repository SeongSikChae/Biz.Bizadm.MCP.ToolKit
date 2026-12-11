using System.Text.Json.Nodes;

using ModelContextProtocol;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeSemantic;

[TestClass]
public sealed class CodeFindReferencesPositionTests
{
    [TestMethod]
    public async Task Find_NameWithTwoCandidates_UsesFirstColumn()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteAndRestoreBasic(area);
        using SemanticServer server = area.StartServer(CodeSemanticFixtures.MainRoot);

        JsonNode byName = await server.FindAsync("main", "Lib/Use.cs", 7, name: "Target");
        JsonNode byColumn = await server.FindAsync("main", "Lib/Use.cs", 7, 25);

        SemanticAssert.AreSame(byColumn, byName);
        SemanticAssert.AreSame(CodeSemanticFixtures.ExpectedBasic(), byName);
    }

    [TestMethod]
    public async Task Find_NameWithoutAtSign_MatchesAtPrefixedIdentifier()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteAt(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("at", "At.slnx"));

        JsonNode byName = await server.FindAsync("at", "Lib/At.cs", 8, name: "class");
        JsonNode byColumn = await server.FindAsync("at", "Lib/At.cs", 8, 16);

        SemanticAssert.AreSame(byColumn, byName);
        Assert.AreEqual(1, byName["total"]!.GetValue<int>());
    }

    [TestMethod]
    public async Task Find_NameSkipsNullSymbolCandidates()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteAt(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("at", "At.slnx"));

        JsonNode byName = await server.FindAsync("at", "Lib/At.cs", 11, name: "Target");
        JsonNode byColumn = await server.FindAsync("at", "Lib/At.cs", 11, 54);

        SemanticAssert.AreSame(byColumn, byName);
        Assert.AreEqual(1, byName["total"]!.GetValue<int>());
        CollectionAssert.AreEqual(new[] { "Lib/At.cs:11:54" }, SemanticAssert.Refs(byName));
    }

    [TestMethod]
    public async Task Find_PositionInInactiveRegionOfFirstDocument_StillResolves()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteMulti(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("multi", "Multi.slnx"));

        JsonNode byColumn = await server.FindAsync("multi", "Mt/Over.cs", 20, 38);
        JsonNode byName = await server.FindAsync("multi", "Mt/Over.cs", 20, name: "Plain");
        JsonNode declaration = await server.FindAsync("multi", "Mt/Over.cs", 13, 24);

        SemanticAssert.AreSame(declaration, byColumn);
        SemanticAssert.AreSame(declaration, byName);
        Assert.AreEqual(3, declaration["total"]!.GetValue<int>());
    }

    [TestMethod]
    public async Task Find_PathWithDifferentCase_EqualsActualCase()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteAndRestoreBasic(area);
        if (!File.Exists(area.FullPath("lib/API.cs")))
            Assert.Inconclusive("The file system is case-sensitive.");
        using SemanticServer server = area.StartServer(CodeSemanticFixtures.MainRoot);

        JsonNode differentCase = await server.FindAsync("main", "lib/API.cs", 12, 23);
        JsonNode actualCase = await server.FindAsync("main", "Lib/Api.cs", 12, 23);

        SemanticAssert.AreSame(actualCase, differentCase);
        SemanticAssert.AreSame(CodeSemanticFixtures.ExpectedBasic(), differentCase);
    }

    [TestMethod]
    public async Task Find_NameCandidatesDifferInFirstDocument_Throws()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteMulti(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("multi", "Multi.slnx"));

        McpException error = await Assert.ThrowsExactlyAsync<McpException>(() => server.FindAsync("multi", "Mt/Over.cs", 22, name: "Foo"));

        foreach (string expected in new[] { "Foo", "22", "39", "49" })
            StringAssert.Contains(error.Message, expected);
    }

    [TestMethod]
    public async Task Find_NameCandidatesDifferOnlyInLaterDocument_UsesFirstDocument()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteMulti(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("multi", "Multi.slnx"));

        JsonNode byName = await server.FindAsync("multi", "Mt/Over.cs", 23, name: "Qux");
        JsonNode byColumn = await server.FindAsync("multi", "Mt/Over.cs", 23, 39);

        SemanticAssert.AreSame(byColumn, byName);
    }
}

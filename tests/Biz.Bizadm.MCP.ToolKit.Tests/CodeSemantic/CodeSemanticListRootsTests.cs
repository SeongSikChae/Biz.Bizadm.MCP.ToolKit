using System.Text.Json.Nodes;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeSemantic;

[TestClass]
public sealed class CodeSemanticListRootsTests
{
    [TestMethod]
    public void ListRoots_ReturnsNameAndDescriptionOnly_WithoutOpening()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteBasic(area);
        CodeSemanticFixtures.WriteCfg(area, restore: false);
        using SemanticServer server = area.StartServer(
            new SemanticRootSpec("main", "Basic.slnx", Configuration: "Release", Description: "메인"),
            new SemanticRootSpec("second", "Cfg.slnx"));

        string response = server.Tool.ListRoots();
        JsonArray roots = SemanticAssert.Parse(response).AsArray();

        Assert.AreEqual(2, roots.Count);
        foreach (JsonNode? item in roots)
            CollectionAssert.AreEquivalent(new[] { "name", "description" }, item!.AsObject().Select(p => p.Key).ToArray());
        Assert.AreEqual("main", roots[0]!["name"]!.GetValue<string>());
        Assert.AreEqual("메인", roots[0]!["description"]!.GetValue<string>());
        Assert.AreEqual("second", roots[1]!["name"]!.GetValue<string>());
        Assert.IsNull(roots[1]!["description"]);
        Assert.IsFalse(response.Contains(Path.GetFileName(area.Base), StringComparison.Ordinal));
        Assert.IsFalse(response.Contains("Release", StringComparison.Ordinal));
        foreach (string name in new[] { "main", "second" })
        {
            Assert.AreEqual(0, server.Cache.OpenCount(name));
            Assert.IsFalse(server.Cache.IsLoaded(name));
        }
    }
}

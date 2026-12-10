using System.Text.Json.Nodes;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeAnalysis;

[TestClass]
public sealed class CodeListRootsTests
{
    [TestMethod]
    public void ListRoots_ReturnsNameAndDescriptionOnly()
    {
        string mainPath = Path.Combine(Path.GetTempPath(), "secret-root-xyz");
        string secondPath = Path.Combine(Path.GetTempPath(), "second-root-abc");
        var tool = CodeAnalysisTestSupport.CreateTool(("main", mainPath, "메인"), ("second", secondPath, null));

        string json = tool.ListRoots();
        JsonArray roots = CodeAnalysisTestSupport.Parse(json).AsArray();

        Assert.HasCount(2, roots);
        foreach (JsonNode? root in roots)
            CollectionAssert.AreEqual(new[] { "name", "description" }, root!.AsObject().Select(p => p.Key).ToArray());
        Assert.AreEqual("main", (string?)roots[0]!["name"]);
        Assert.AreEqual("메인", (string?)roots[0]!["description"]);
        Assert.AreEqual("second", (string?)roots[1]!["name"]);
        Assert.IsNull(roots[1]!["description"]);
        Assert.DoesNotContain("secret-root-xyz", json);
        Assert.DoesNotContain("second-root-abc", json);
        Assert.DoesNotContain(mainPath, json);
        Assert.DoesNotContain(JsonValue.Create(mainPath)!.ToJsonString(), json);
    }
}

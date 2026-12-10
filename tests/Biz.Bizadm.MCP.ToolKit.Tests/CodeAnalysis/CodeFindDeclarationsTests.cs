using System.Text.Json.Nodes;

using Biz.Bizadm.MCP.ToolKit.Tools.CodeAnalysis;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeAnalysis;

[TestClass]
public sealed class CodeFindDeclarationsTests
{
    private const string TargetClass = "class Target { }";

    private static JsonObject Find(CodeAnalysisTools tool, string? path = null, int? limit = null, string name = "Target")
        => CodeAnalysisTestSupport.Parse(tool.FindDeclarations("main", name, path, limit)).AsObject();

    private static string[] Paths(JsonObject result)
        => [.. result["items"]!.AsArray().Select(i => (string)i!["path"]!).Order(StringComparer.Ordinal)];

    private static void WriteTargets(TempCodeRoot root, params string[] relatives)
    {
        foreach (string relative in relatives)
            root.Write(relative, TargetClass);
    }

    [TestMethod]
    public void Find_SameNameInTwoFiles_ExactMatchOnly()
    {
        using TempCodeRoot root = new();
        root.Write("a.cs", TargetClass);
        root.Write("sub/b.cs", TargetClass);
        root.Write("c.cs", "class target { }\nclass TargetX { }\nclass XTarget { }\n");

        JsonObject result = Find(root.CreateTool());

        Assert.AreEqual(2, (int)result["total"]!);
        CollectionAssert.AreEqual(new[] { "a.cs", "sub/b.cs" }, Paths(result));
    }

    [TestMethod]
    public void Find_ItemsMatchOutlineAndContainerIsOuterNames()
    {
        using TempCodeRoot root = new();
        root.Write("Nest.cs", CodeAnalysisTestSupport.Lines(
            "namespace N1.N2",
            "{",
            "    public class Outer",
            "    {",
            "        public class Inner",
            "        {",
            "            public void Target() { }",
            "        }",
            "        public void Target(int x) { }",
            "    }",
            "}"));
        root.Write("Top.cs", TargetClass);
        var tool = root.CreateTool();

        JsonObject result = Find(tool);
        JsonArray items = result["items"]!.AsArray();

        Assert.AreEqual(3, (int)result["total"]!);
        Assert.HasCount(3, items);
        Dictionary<string, List<string>> containers = [];
        foreach (JsonNode? node in items)
        {
            JsonObject item = node!.AsObject();
            string path = (string)item["path"]!;
            if (!containers.TryGetValue(path, out List<string>? list))
                containers[path] = list = [];
            list.Add((string)item["container"]!);

            JsonObject outline = CodeAnalysisTestSupport.Parse(tool.Outline("main", path)).AsObject();
            JsonObject same = CodeAnalysisTestSupport.Flatten(outline["declarations"]!.AsArray())
                .Select(e => e.Item)
                .Single(d => (int)d["line"]! == (int)item["line"]! && (string?)d["kind"] == (string?)item["kind"]);
            foreach (string key in new[] { "kind", "name", "line", "endLine", "signature" })
                Assert.AreEqual(same[key]!.ToJsonString(), item[key]!.ToJsonString(), key);
            Assert.IsFalse(item.ContainsKey("members"));
        }

        CollectionAssert.AreEquivalent(new[] { "N1.N2.Outer.Inner", "N1.N2.Outer" }, containers["Nest.cs"]);
        CollectionAssert.AreEqual(new[] { string.Empty }, containers["Top.cs"]);
    }

    private static void WriteTree(TempCodeRoot root)
    {
        WriteTargets(root, "a.cs", "sub/b.cs", "sub/deep/c.cs", "sub/U.CS", "other/d.cs");
    }

    [TestMethod]
    public void Find_PathSelectsScope()
    {
        using TempCodeRoot root = new();
        WriteTree(root);
        var tool = root.CreateTool();

        Assert.AreEqual(5, (int)Find(tool)["total"]!);
        Assert.AreEqual(5, (int)Find(tool, "")["total"]!);

        JsonObject sub = Find(tool, "sub");
        Assert.AreEqual(3, (int)sub["total"]!);
        CollectionAssert.AreEqual(new[] { "sub/U.CS", "sub/b.cs", "sub/deep/c.cs" }, Paths(sub));

        JsonObject file = Find(tool, "sub/b.cs");
        Assert.AreEqual(1, (int)file["total"]!);
        CollectionAssert.AreEqual(new[] { "sub/b.cs" }, Paths(file));

        JsonObject other = Find(tool, "other");
        Assert.AreEqual(1, (int)other["total"]!);
        CollectionAssert.AreEqual(new[] { "other/d.cs" }, Paths(other));
    }

    [TestMethod]
    public void Find_IncludesHiddenAndDotPrefixedEntries()
    {
        using TempCodeRoot root = new();
        WriteTargets(root, "v.cs", ".dot/e.cs", ".dotfile.cs");
        List<string> expected = ["v.cs", ".dot/e.cs", ".dotfile.cs"];
        if (OperatingSystem.IsWindows())
        {
            WriteTargets(root, "hid/f.cs", "hidf.cs", "sys/g.cs");
            File.SetAttributes(Path.Combine(root.FullPath, "hid"), FileAttributes.Hidden);
            File.SetAttributes(Path.Combine(root.FullPath, "hidf.cs"), FileAttributes.Hidden);
            File.SetAttributes(Path.Combine(root.FullPath, "sys"), FileAttributes.System);
            expected.AddRange(["hid/f.cs", "hidf.cs", "sys/g.cs"]);
        }

        JsonObject result = Find(root.CreateTool());

        Assert.AreEqual(expected.Count, (int)result["total"]!);
        CollectionAssert.AreEquivalent(expected, Paths(result));
    }

    [TestMethod]
    public void Find_SkipsBinAndObjAtAnyDepth()
    {
        using TempCodeRoot root = new();
        WriteTree(root);
        WriteTargets(root, "bin/e.cs", "obj/f.cs", "sub/bin/g.cs", "sub/deep/obj/h.cs", "sub/obj/i/j.cs");
        var tool = root.CreateTool();

        JsonObject all = Find(tool);
        JsonObject sub = Find(tool, "sub");

        Assert.AreEqual(5, (int)all["total"]!);
        Assert.AreEqual(3, (int)sub["total"]!);
        foreach (string path in Paths(all).Concat(Paths(sub)))
        {
            string[] segments = path.Split('/');
            Assert.DoesNotContain("bin", segments, path);
            Assert.DoesNotContain("obj", segments, path);
        }
    }

    [TestMethod]
    public void Find_FileOverSizeLimit_IsSkippedWithoutError()
    {
        using TempCodeRoot root = new();
        root.Write("ok.cs", TargetClass);
        root.WriteSized("big.cs", CodeAnalysisTestSupport.SizeLimit + 1);
        root.WriteSized("edge.cs", CodeAnalysisTestSupport.SizeLimit);
        var tool = root.CreateTool();

        JsonObject all = Find(tool);
        JsonObject big = Find(tool, "big.cs");

        Assert.AreEqual(2, (int)all["total"]!);
        CollectionAssert.AreEqual(new[] { "edge.cs", "ok.cs" }, Paths(all));
        Assert.AreEqual(0, (int)big["total"]!);
        Assert.IsEmpty(big["items"]!.AsArray());
    }

    private static string ManyTargets(int count)
        => string.Join("\n", Enumerable.Range(0, count).Select(i => $"public void Target(int p{i}) {{ }}"));

    [TestMethod]
    [DataRow(10, 10, 30, true)]
    [DataRow(30, 30, 30, false)]
    [DataRow(100, 30, 30, false)]
    public void Find_LimitAndTruncated(int limit, int itemCount, int total, bool truncated)
    {
        using TempCodeRoot root = new();
        root.Write("m.cs", $"class Host\n{{\n{ManyTargets(30)}\n}}\n");

        JsonObject result = Find(root.CreateTool(), limit: limit);

        Assert.AreEqual(itemCount, result["items"]!.AsArray().Count);
        Assert.AreEqual(total, (int)result["total"]!);
        Assert.AreEqual(truncated, (bool)result["truncated"]!);
    }

    [TestMethod]
    [DataRow(null, 25)]
    [DataRow(0, 1)]
    [DataRow(-5, 1)]
    [DataRow(1, 1)]
    [DataRow(100, 100)]
    [DataRow(101, 100)]
    [DataRow(1000, 100)]
    public void Find_LimitIsClamped(int? limit, int itemCount)
    {
        using TempCodeRoot root = new();
        root.Write("m.cs", $"class Host\n{{\n{ManyTargets(150)}\n}}\n");

        JsonObject result = Find(root.CreateTool(), limit: limit);

        Assert.AreEqual(itemCount, result["items"]!.AsArray().Count);
        Assert.AreEqual(150, (int)result["total"]!);
        Assert.IsTrue((bool)result["truncated"]!);
    }

    [TestMethod]
    public void Find_ResponseOver50000Chars_TruncatesAtLimit()
    {
        using TempCodeRoot root = new();
        string parameters = string.Join(", ", Enumerable.Range(0, 70).Select(i => $"int p{i:D2}"));
        string text = $"public class Host {{ public void Target(\n{parameters}\n) {{ }} }}\n";
        for (int i = 0; i < 120; i++)
            root.Write($"f{i:D3}.cs", text);

        string json = root.CreateTool().FindDeclarations("main", "Target", null, 100);
        JsonObject result = CodeAnalysisTestSupport.Parse(json).AsObject();
        JsonArray items = result["items"]!.AsArray();

        Assert.IsLessThanOrEqualTo(50000, json.Length);
        Assert.AreEqual(120, (int)result["total"]!);
        Assert.IsTrue((bool)result["truncated"]!);
        Assert.IsLessThan(100, items.Count);
        Assert.IsNotEmpty(items);
        int last = items[^1]!.ToJsonString(new System.Text.Json.JsonSerializerOptions
        {
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }).Length;
        Assert.IsGreaterThan(50000, json.Length + 1 + last);
    }
}

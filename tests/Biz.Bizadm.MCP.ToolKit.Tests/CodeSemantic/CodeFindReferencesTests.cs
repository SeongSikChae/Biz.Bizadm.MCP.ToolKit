using System.Text.Json.Nodes;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.MSBuild;
using ModelContextProtocol;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeSemantic;

[TestClass]
public sealed class CodeFindReferencesTests
{
    private static string[] RefsOf(JsonNode response) => [.. SemanticAssert.Refs(response)];

    [TestMethod]
    [DataRow("Release", 1)]
    [DataRow("Foo", 1)]
    [DataRow("", 2)]
    [DataRow(null, 2)]
    public async Task Find_ConfigurationSelectsIfRegion(string? configuration, int expectedTotal)
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteCfg(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("cfg", "Cfg.slnx", Configuration: configuration));

        JsonNode response = await server.FindAsync("cfg", "P/Cfg.cs", 5, 24);

        Assert.AreEqual(expectedTotal, response["total"]!.GetValue<int>());
        string[] expected = expectedTotal == 1 ? ["P/Cfg.cs:13:9"] : ["P/Cfg.cs:10:9", "P/Cfg.cs:11:9"];
        CollectionAssert.AreEqual(expected, RefsOf(response));
    }

    [TestMethod]
    public async Task Find_ProjectLoadFailure_ReturnsOthersAndWarnings()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteBroken(area);
        List<string> expectedMessages = [];
        using (MSBuildWorkspace workspace = MSBuildWorkspace.Create())
        {
            workspace.RegisterWorkspaceFailedHandler(args =>
            {
                if (args.Diagnostic.Kind == WorkspaceDiagnosticKind.Failure)
                    expectedMessages.Add(args.Diagnostic.Message);
            });
            await workspace.OpenSolutionAsync(area.FullPath("Broken.slnx"));
        }

        Assert.IsNotEmpty(expectedMessages);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("broken", "Broken.slnx"));

        JsonNode response = await server.FindAsync("broken", "Lib/Api.cs", 5, 23);

        Assert.AreEqual(1, response["total"]!.GetValue<int>());
        CollectionAssert.AreEqual(new[] { "Lib/Api.cs:10:36" }, RefsOf(response));
        string[] warnings = [.. response["warnings"]!.AsArray().Select(w => w!.GetValue<string>())];
        Assert.AreEqual(expectedMessages.Count + 1, warnings.Length);
        foreach (string message in expectedMessages)
            Assert.AreEqual(1, warnings.Count(w => w == message), message);
        string badProject = area.FullPath("Bad/Bad.csproj");
        Assert.AreEqual(1, warnings.Except(expectedMessages).Count(w => w.Contains(badProject, StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    [DataRow("missing")]
    [DataRow("empty")]
    public async Task Find_OpenFailure_ThrowsWithRootName(string rootName)
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteBasic(area);
        area.Write("Empty.slnx", CodeSemanticFixtures.Lines("<Solution>", "</Solution>"));
        using SemanticServer server = area.StartServer(new SemanticRootSpec("missing", "Nope.slnx"), new SemanticRootSpec("empty", "Empty.slnx"));
        string? expectedMessage = null;
        if (rootName == "missing")
        {
            using MSBuildWorkspace workspace = MSBuildWorkspace.Create();
            try
            {
                await workspace.OpenSolutionAsync(area.FullPath("Nope.slnx"));
            }
            catch (Exception ex)
            {
                expectedMessage = ex.Message;
            }

            Assert.IsNotNull(expectedMessage);
        }

        McpException error = await Assert.ThrowsExactlyAsync<McpException>(() => server.FindAsync(rootName, "Lib/Api.cs", 1, 1));

        StringAssert.Contains(error.Message, rootName);
        if (expectedMessage is not null)
            StringAssert.Contains(error.Message, expectedMessage);
    }

    [TestMethod]
    public async Task Find_SameNameOverloadsAndOtherTypes_AreNotMixed()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteAndRestoreBasic(area);
        using SemanticServer server = area.StartServer(CodeSemanticFixtures.MainRoot);
        (int otherLine, int otherColumn) = area.Locate("Lib/Api.cs", "Target(int value) => value;", 2);

        JsonNode intTarget = await server.FindAsync("main", "Lib/Api.cs", 12, 23);
        JsonNode stringTarget = await server.FindAsync("main", "Lib/Api.cs", 14, 23);
        JsonNode otherTarget = await server.FindAsync("main", "Lib/Api.cs", otherLine, otherColumn);

        Assert.AreEqual(21, otherLine);
        SemanticAssert.AreSame(CodeSemanticFixtures.ExpectedBasic(), intTarget);
        Assert.AreEqual(1, stringTarget["total"]!.GetValue<int>());
        CollectionAssert.AreEqual(new[] { "Lib/Use.cs:9:24" }, RefsOf(stringTarget));
        Assert.AreEqual(1, otherTarget["total"]!.GetValue<int>());
        CollectionAssert.AreEqual(new[] { "Lib/Use.cs:10:33" }, RefsOf(otherTarget));
    }

    [TestMethod]
    public async Task Find_ReferencingProject_IsIncluded()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteAndRestoreBasic(area);
        using SemanticServer server = area.StartServer(CodeSemanticFixtures.MainRoot);

        JsonNode response = await server.FindAsync("main", "Lib/Api.cs", 12, 23);

        JsonNode caller = response["files"]!.AsArray().Single(f => f!["path"]!.GetValue<string>() == "App/Caller.cs")!;
        Assert.AreEqual(5, caller["references"]![0]!["line"]!.GetValue<int>());
        Assert.AreEqual(44, caller["references"]![0]!["column"]!.GetValue<int>());
    }

    [TestMethod]
    public async Task Find_FromDeclarationAndFromUsage_AreEqual()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteAndRestoreBasic(area);
        using SemanticServer server = area.StartServer(CodeSemanticFixtures.MainRoot);

        JsonNode fromDeclaration = await server.FindAsync("main", "Lib/Api.cs", 12, 23);
        JsonNode fromUsage = await server.FindAsync("main", "Lib/Use.cs", 7, 25);

        SemanticAssert.AreSame(fromDeclaration, fromUsage);
        SemanticAssert.AreSame(CodeSemanticFixtures.ExpectedBasic(), fromUsage);
    }

    [TestMethod]
    public async Task Find_MultiTargetProject_ReportsEachReferenceOnce()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteMulti(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("multi", "Multi.slnx"));

        JsonNode response = await server.FindAsync("multi", "Mt/Over.cs", 13, 24);

        Assert.AreEqual(3, response["total"]!.GetValue<int>());
        CollectionAssert.AreEqual(new[] { "Mt/Over.cs:18:36", "Mt/Over.cs:18:47", "Mt/Over.cs:20:38" }, RefsOf(response));
    }

    [TestMethod]
    public async Task Find_NoReferences_ReturnsZeroTotal()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteAndRestoreBasic(area);
        using SemanticServer server = area.StartServer(CodeSemanticFixtures.MainRoot);
        (int line, int column) = area.Locate("Lib/Api.cs", "Unused");

        JsonNode response = await server.FindAsync("main", "Lib/Api.cs", line, column);

        SemanticAssert.AreSame(SemanticAssert.Parse("""{"total":0,"truncated":false,"files":[],"excluded":{"outsideRoot":0,"generated":0,"metadata":0}}"""), response);
    }

    [TestMethod]
    [DataRow(10, 10, 150, true, 7, 16)]
    [DataRow(150, 100, 150, true, 7, 106)]
    [DataRow(100, 100, 150, true, 7, 106)]
    public async Task Find_LimitAndTruncated_Bulk(int limit, int included, int total, bool truncated, int firstLine, int lastLine)
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteBulk(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("bulk", "Bulk.slnx"));

        JsonNode response = await server.FindAsync("bulk", "B/Api.cs", 5, 24, limit: limit);

        string[] refs = RefsOf(response);
        Assert.AreEqual(included, refs.Length);
        Assert.AreEqual(total, response["total"]!.GetValue<int>());
        Assert.AreEqual(truncated, response["truncated"]!.GetValue<bool>());
        CollectionAssert.AreEqual(Enumerable.Range(firstLine, lastLine - firstLine + 1).Select(n => $"B/Bulk.cs:{n}:13").ToArray(), refs);
    }

    [TestMethod]
    [DataRow(3, 3, true)]
    [DataRow(4, 4, false)]
    [DataRow(10, 4, false)]
    public async Task Find_LimitAndTruncated_Basic(int limit, int included, bool truncated)
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteAndRestoreBasic(area);
        using SemanticServer server = area.StartServer(CodeSemanticFixtures.MainRoot);

        JsonNode response = await server.FindAsync("main", "Lib/Api.cs", 12, 23, limit: limit);

        string[] all = ["App/Caller.cs:5:44", "Lib/Use.cs:7:25", "Lib/Use.cs:7:41", "Lib/Use.cs:8:26"];
        CollectionAssert.AreEqual(all.Take(included).ToArray(), RefsOf(response));
        Assert.AreEqual(4, response["total"]!.GetValue<int>());
        Assert.AreEqual(truncated, response["truncated"]!.GetValue<bool>());
    }

    [TestMethod]
    [DataRow(null, 25)]
    [DataRow(0, 1)]
    [DataRow(-5, 1)]
    [DataRow(1, 1)]
    [DataRow(100, 100)]
    [DataRow(101, 100)]
    [DataRow(1000, 100)]
    public async Task Find_LimitIsClamped(int? limit, int expectedIncluded)
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteBulk(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("bulk", "Bulk.slnx"));

        JsonNode response = await server.FindAsync("bulk", "B/Api.cs", 5, 24, limit: limit);

        Assert.AreEqual(expectedIncluded, RefsOf(response).Length);
        Assert.AreEqual(150, response["total"]!.GetValue<int>());
        Assert.IsTrue(response["truncated"]!.GetValue<bool>());
    }

    [TestMethod]
    public async Task Find_ResponseOver50000Chars_TruncatesAtLimit()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteLong(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("long", "Long.slnx"));

        string r100 = await server.FindRawAsync("long", "L/Api.cs", 5, 24, limit: 100);
        JsonNode parsed = SemanticAssert.Parse(r100);
        int included = RefsOf(parsed).Length;
        string rn = await server.FindRawAsync("long", "L/Api.cs", 5, 24, limit: included);
        string rn1 = await server.FindRawAsync("long", "L/Api.cs", 5, 24, limit: included - 1);

        Assert.IsLessThanOrEqualTo(50_000, r100.Length);
        Assert.AreEqual(90, parsed["total"]!.GetValue<int>());
        Assert.IsTrue(parsed["truncated"]!.GetValue<bool>());
        Assert.IsLessThan(90, included);
        Assert.AreEqual(r100, rn);
        Assert.IsGreaterThan(50_000, rn.Length + (rn.Length - rn1.Length));
    }

    [TestMethod]
    public async Task Find_UnrestoredProject_WarnsWithProjectPath()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteRestore(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("nr", "Nr.slnx"));
        (int line, int column) = area.Locate("Nr/Use.cs", "Make() =>");

        JsonNode response = await server.FindAsync("nr", "Nr/Use.cs", line, column);

        Assert.AreEqual(1, response["total"]!.GetValue<int>());
        CollectionAssert.AreEqual(new[] { "Nr/Use.cs:9:37" }, RefsOf(response));
        JsonArray warnings = response["warnings"]!.AsArray();
        Assert.AreEqual(1, warnings.Count, warnings.ToJsonString());
        StringAssert.Contains(warnings[0]!.GetValue<string>(), area.FullPath("Nr/Nr.csproj"), StringComparison.OrdinalIgnoreCase);
    }

    [TestMethod]
    public async Task Find_ResultOrder_IsOrdinalByPathThenLineColumn()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteOrd(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("ord", "Ord.slnx"));

        JsonNode response = await server.FindAsync("ord", "O/Api.cs", 5, 24, limit: 100);

        Assert.AreEqual(12, response["total"]!.GetValue<int>());
        Assert.AreEqual("O/B.cs, O/Z.cs, O/_u.cs, O/a.cs", SemanticAssert.FilesText(response));
        foreach (JsonNode? file in response["files"]!.AsArray())
        {
            CollectionAssert.AreEqual(new[] { "7:13", "7:25", "8:13" },
                file!["references"]!.AsArray().Select(r => $"{r!["line"]}:{r["column"]}").ToArray());
        }
    }

    [TestMethod]
    public async Task Find_NoWarnings_OmitsWarningsKey()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteAndRestoreBasic(area);
        using SemanticServer server = area.StartServer(CodeSemanticFixtures.MainRoot);

        JsonNode response = await server.FindAsync("main", "Lib/Api.cs", 12, 23);

        Assert.IsFalse(response.AsObject().ContainsKey("warnings"));
    }

    [TestMethod]
    public async Task Find_NoConfiguration_EnablesDebugRegion()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteCfg(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("cfg", "Cfg.slnx"));

        JsonNode response = await server.FindAsync("cfg", "P/Cfg.cs", 5, 24);

        Assert.AreEqual(2, response["total"]!.GetValue<int>());
        CollectionAssert.AreEqual(new[] { "P/Cfg.cs:10:9", "P/Cfg.cs:11:9" }, RefsOf(response));
    }

    [TestMethod]
    public async Task Find_SameFileImportedWithDifferentCase_CountsOnce()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Inconclusive("Case-only path differences are checked on Windows only.");

        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteDup(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("dup", "Dup.slnx"));

        JsonNode response = await server.FindAsync("dup", "Lib/Mark.cs", 5, 24);

        Assert.AreEqual(2, response["total"]!.GetValue<int>());
        JsonArray files = response["files"]!.AsArray();
        Assert.AreEqual(2, files.Count);
        JsonNode mark = files.Single(f => f!["path"]!.GetValue<string>() == "Lib/Mark.cs")!;
        JsonNode common = files.Single(f => string.Equals(f!["path"]!.GetValue<string>(), "Common/Use.cs", StringComparison.OrdinalIgnoreCase))!;
        CollectionAssert.AreEqual(new[] { "7:32" }, mark["references"]!.AsArray().Select(r => $"{r!["line"]}:{r["column"]}").ToArray());
        CollectionAssert.AreEqual(new[] { "5:45" }, common["references"]!.AsArray().Select(r => $"{r!["line"]}:{r["column"]}").ToArray());
    }

    [TestMethod]
    public async Task Find_CsprojRoot_OpensProject()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteAndRestoreBasic(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("lib", "Lib/Lib.csproj"));

        JsonNode response = await server.FindAsync("lib", "Api.cs", 12, 23);

        Assert.AreEqual("Use.cs", SemanticAssert.FilesText(response));
        CollectionAssert.AreEqual(new[] { "Use.cs:7:25", "Use.cs:7:41", "Use.cs:8:26" }, RefsOf(response));
    }
}

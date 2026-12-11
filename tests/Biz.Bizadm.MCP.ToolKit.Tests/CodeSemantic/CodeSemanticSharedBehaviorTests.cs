using System.Text.Json.Nodes;

using Microsoft.CodeAnalysis.MSBuild;
using ModelContextProtocol;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeSemantic;

/// <summary>두 Tool이 함께 쓰는 위치 해석과 작업 공간 캐시가 <c>code_symbol_info</c>에서도 같게 동작하는지 본다.</summary>
[TestClass]
public sealed class CodeSemanticSharedBehaviorTests
{
    [TestMethod]
    public async Task Info_FirstCallOpensWorkspace_NotBefore()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteAndRestoreBasic(area);
        using SemanticServer server = area.StartServer(CodeSemanticFixtures.MainRoot);

        int openCountBefore = server.Cache.OpenCount("main");
        bool loadedBefore = server.Cache.IsLoaded("main");
        JsonNode response = await server.InfoAsync("main", "Lib/Api.cs", 12, 23);

        Assert.AreEqual(0, openCountBefore);
        Assert.IsFalse(loadedBefore);
        Assert.AreEqual(1, server.Cache.OpenCount("main"));
        Assert.IsTrue(server.Cache.IsLoaded("main"));
        SemanticAssert.AreSame(CodeSemanticFixtures.ExpectedTargetInfo(), response);
    }

    [TestMethod]
    public async Task Info_ProjectLoadFailure_ReturnsAndWarns()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteBroken(area);
        List<string> expectedMessages = [];
        using (MSBuildWorkspace workspace = MSBuildWorkspace.Create())
        {
            workspace.RegisterWorkspaceFailedHandler(args =>
            {
                if (args.Diagnostic.Kind == Microsoft.CodeAnalysis.WorkspaceDiagnosticKind.Failure)
                    expectedMessages.Add(args.Diagnostic.Message);
            });
            await workspace.OpenSolutionAsync(area.FullPath("Broken.slnx"));
        }

        Assert.IsNotEmpty(expectedMessages);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("broken", "Broken.slnx"));

        JsonNode response = await server.InfoAsync("broken", "Lib/Api.cs", 5, 23);

        Assert.AreEqual("Method", response["kind"]!.GetValue<string>());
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
    public async Task Info_OpenFailure_ThrowsWithRootName(string rootName)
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

        McpException error = await Assert.ThrowsExactlyAsync<McpException>(() => server.InfoAsync(rootName, "Lib/Api.cs", 1, 1));

        StringAssert.Contains(error.Message, rootName);
        if (expectedMessage is not null)
            StringAssert.Contains(error.Message, expectedMessage);
    }

    [TestMethod]
    public async Task Info_UnrestoredProject_WarnsWithProjectPath()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteRestore(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("nr", "Nr.slnx"));
        (int line, int column) = area.Locate("Nr/Use.cs", "Make() =>");

        JsonNode response = await server.InfoAsync("nr", "Nr/Use.cs", line, column);

        Assert.AreEqual(7, line);
        Assert.AreEqual("Method", response["kind"]!.GetValue<string>());
        JsonArray warnings = response["warnings"]!.AsArray();
        Assert.AreEqual(1, warnings.Count, warnings.ToJsonString());
        StringAssert.Contains(warnings[0]!.GetValue<string>(), area.FullPath("Nr/Nr.csproj"), StringComparison.OrdinalIgnoreCase);
    }

    [TestMethod]
    public async Task Info_NoWarnings_OmitsWarningsKey()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteAndRestoreBasic(area);
        using SemanticServer server = area.StartServer(CodeSemanticFixtures.MainRoot);

        JsonNode response = await server.InfoAsync("main", "Lib/Api.cs", 12, 23);

        Assert.IsFalse(response.AsObject().ContainsKey("warnings"));
    }
}

using System.Text;
using System.Text.Json.Nodes;

using Biz.Bizadm.MCP.ToolKit.CodeSemantic;
using ModelContextProtocol;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeSemantic;

[TestClass]
public sealed class CodeSemanticWorkspaceLifecycleTests
{
    private static Task<JsonNode> FindTarget(SemanticServer server, string root = "main", CancellationToken cancellationToken = default)
        => server.FindAsync(root, "Lib/Api.cs", 12, 23, cancellationToken: cancellationToken);

    private static string InsertAfter(string text, string anchor, string added)
        => text.Replace(anchor + "\n", anchor + "\n" + added + "\n", StringComparison.Ordinal);

    private static (SemanticWorkArea Area, SemanticServer Server) StartBasic()
    {
        SemanticWorkArea area = new();
        try
        {
            CodeSemanticFixtures.WriteAndRestoreBasic(area);
            return (area, area.StartServer(CodeSemanticFixtures.MainRoot));
        }
        catch
        {
            area.Dispose();
            throw;
        }
    }

    [TestMethod]
    public async Task FirstCall_OpensWorkspace_NotBefore()
    {
        (SemanticWorkArea area, SemanticServer server) = StartBasic();
        using (area)
        using (server)
        {
            Assert.AreEqual(0, server.Cache.OpenCount("main"));
            Assert.IsFalse(server.Cache.IsLoaded("main"));

            JsonNode response = await FindTarget(server);

            Assert.AreEqual(1, server.Cache.OpenCount("main"));
            Assert.IsTrue(server.Cache.IsLoaded("main"));
            SemanticAssert.AreSame(CodeSemanticFixtures.ExpectedBasic(), response);
        }
    }

    [TestMethod]
    public async Task UnchangedFiles_NoReopen()
    {
        (SemanticWorkArea area, SemanticServer server) = StartBasic();
        using (area)
        using (server)
        {
            for (int i = 0; i < 3; i++)
                SemanticAssert.AreSame(CodeSemanticFixtures.ExpectedBasic(), await FindTarget(server));

            Assert.AreEqual(1, server.Cache.OpenCount("main"));
        }
    }

    [TestMethod]
    public async Task OverlappingCalls_OpenOnce()
    {
        (SemanticWorkArea area, SemanticServer server) = StartBasic();
        using (area)
        using (server)
        {
            TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
            server.Cache.OpenGate = (_, _) => release.Task;

            Task<JsonNode>[] calls = [FindTarget(server), FindTarget(server), FindTarget(server)];
            await SemanticAssert.WaitUntilAsync(() => server.Cache.WaiterCount("main") == 3, "three waiters");
            release.SetResult();
            JsonNode[] responses = await Task.WhenAll(calls);

            foreach (JsonNode response in responses)
                SemanticAssert.AreSame(CodeSemanticFixtures.ExpectedBasic(), response);
            Assert.AreEqual(1, server.Cache.OpenCount("main"));
        }
    }

    [TestMethod]
    public async Task EditedDocument_IsReflectedWithoutReopen()
    {
        (SemanticWorkArea area, SemanticServer server) = StartBasic();
        using (area)
        using (server)
        {
            await FindTarget(server);
            area.Touch("Lib/Use.cs", InsertAfter(area.Read("Lib/Use.cs"), "        int other = new Other().Target(4);", "        int added = Api.Target(7);"));

            JsonNode second = await FindTarget(server);

            Assert.AreEqual(5, second["total"]!.GetValue<int>());
            Assert.AreEqual(1, second["files"]!.AsArray().Single(f => f!["path"]!.GetValue<string>() == "Lib/Use.cs")!["references"]!.AsArray()
                .Count(r => r!["text"]!.GetValue<string>() == "int added = Api.Target(7);"));
            Assert.AreEqual(1, server.Cache.OpenCount("main"));
        }
    }

    [TestMethod]
    public async Task ProjectFileDefineConstant_ReopensAndEnablesRegion()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteDef(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("def", "Def.slnx"));

        JsonNode first = await server.FindAsync("def", "P/Def.cs", 5, 24);
        area.Touch("P/P.csproj", CodeSemanticFixtures.Csproj(properties: "<DefineConstants>$(DefineConstants);EXTRA</DefineConstants>"));
        JsonNode second = await server.FindAsync("def", "P/Def.cs", 5, 24);

        CollectionAssert.AreEqual(new[] { "P/Def.cs:9:9" }, SemanticAssert.Refs(first));
        Assert.AreEqual(1, first["total"]!.GetValue<int>());
        CollectionAssert.AreEqual(new[] { "P/Def.cs:9:9", "P/Def.cs:11:9" }, SemanticAssert.Refs(second));
        Assert.AreEqual(2, second["total"]!.GetValue<int>());
        Assert.AreEqual(2, server.Cache.OpenCount("def"));
    }

    [TestMethod]
    public async Task SolutionFileAddsProject_ReopensAndFindsIt()
    {
        (SemanticWorkArea area, SemanticServer server) = StartBasic();
        using (area)
        using (server)
        {
            await FindTarget(server);
            area.Touch("Basic.slnx", CodeSemanticFixtures.Slnx("Lib/Lib.csproj", "App/App.csproj", "Extra/Extra.csproj"));

            JsonNode second = await FindTarget(server);

            Assert.AreEqual(5, second["total"]!.GetValue<int>());
            Assert.AreEqual("App/Caller.cs, Extra/Late.cs, Lib/Use.cs", SemanticAssert.FilesText(second));
            JsonNode late = second["files"]![1]!["references"]![0]!;
            Assert.AreEqual(5, late["line"]!.GetValue<int>());
            Assert.AreEqual(44, late["column"]!.GetValue<int>());
            Assert.AreEqual("public static int Call() => Fx.Lib.Api.Target(6);", late["text"]!.GetValue<string>());
            Assert.AreEqual(2, server.Cache.OpenCount("main"));
        }
    }

    [TestMethod]
    public async Task DocumentChangedAfterSnapshot_ResultFollowsSnapshot()
    {
        (SemanticWorkArea area, SemanticServer server) = StartBasic();
        using (area)
        using (server)
        {
            await FindTarget(server);
            area.Touch("Lib/Use.cs", InsertAfter(area.Read("Lib/Use.cs"), "        int other = new Other().Target(4);", "        int added = Api.Target(7);"));
            CodeLocationInput input = CodeLocationResolver.Validate(server.Options, "main", "Lib/Api.cs", 12, 23, null);
            using CodeWorkspaceSnapshot snapshot = await server.Cache.GetSnapshotAsync("main", CancellationToken.None);
            string useText = InsertAfter(area.Read("Lib/Use.cs"), "        int added = Api.Target(7);", "        int again = Api.Target(8);");
            area.Touch("Lib/Use.cs", useText);
            area.Touch("App/Caller.cs", InsertAfter(area.Read("App/Caller.cs"), "    public static int Call() => Fx.Lib.Api.Target(5);", "    public static int Another() => Fx.Lib.Api.Target(9);"));

            JsonNode fromSnapshot = SemanticAssert.Parse(await CodeReferenceSearch.FindAsync(snapshot, input, null, CancellationToken.None));
            JsonNode fresh = await FindTarget(server);

            Assert.AreEqual(5, fromSnapshot["total"]!.GetValue<int>());
            string snapshotText = fromSnapshot.ToJsonString();
            StringAssert.Contains(snapshotText, "int added = Api.Target(7);");
            Assert.IsFalse(snapshotText.Contains("Target(8)", StringComparison.Ordinal));
            Assert.IsFalse(snapshotText.Contains("Target(9)", StringComparison.Ordinal));
            Assert.AreEqual(1, fromSnapshot["files"]!.AsArray().Single(f => f!["path"]!.GetValue<string>() == "App/Caller.cs")!["references"]!.AsArray().Count);
            Assert.AreEqual(7, fresh["total"]!.GetValue<int>());
            StringAssert.Contains(fresh.ToJsonString(), "Target(8)");
            StringAssert.Contains(fresh.ToJsonString(), "Target(9)");
        }
    }

    [TestMethod]
    public async Task NewCsFileInProjectFolder_ReopensAndIsFound()
    {
        (SemanticWorkArea area, SemanticServer server) = StartBasic();
        using (area)
        using (server)
        {
            await FindTarget(server);
            area.Write("Lib/Extra2.cs", CodeSemanticFixtures.Lines("namespace Fx.Lib;", "", "public static class Extra2 { public static int Go() => Api.Target(9); }"));

            JsonNode second = await FindTarget(server);

            Assert.AreEqual(5, second["total"]!.GetValue<int>());
            StringAssert.Contains(SemanticAssert.FilesText(second), "Lib/Extra2.cs");
            Assert.AreEqual(2, server.Cache.OpenCount("main"));
        }
    }

    [TestMethod]
    public async Task DeletedDocument_ReopensAndIsGone()
    {
        (SemanticWorkArea area, SemanticServer server) = StartBasic();
        using (area)
        using (server)
        {
            await FindTarget(server);
            area.Delete("Lib/Use.cs");

            JsonNode second = await FindTarget(server);

            Assert.AreEqual(1, second["total"]!.GetValue<int>());
            Assert.AreEqual("App/Caller.cs", SemanticAssert.FilesText(second));
            Assert.AreEqual(2, server.Cache.OpenCount("main"));
        }
    }

    [TestMethod]
    public async Task RestoreAfterOpen_ReopensAndResolvesPackageType()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteRestore(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("nr", "Nr.slnx"));
        (int makeLine, int makeColumn) = area.Locate("Nr/Use.cs", "Make() =>");

        await server.FindAsync("nr", "Nr/Use.cs", makeLine, makeColumn);
        area.Restore("Nr.slnx");
        JsonNode second = await server.FindAsync("nr", "Nr/Use.cs", 7, name: "Humanize");

        Assert.AreEqual(1, second["total"]!.GetValue<int>());
        CollectionAssert.AreEqual(new[] { "Nr/Use.cs:7:49" }, SemanticAssert.Refs(second));
        Assert.IsNull(second["warnings"]);
        Assert.AreEqual(2, server.Cache.OpenCount("nr"));
    }

    [TestMethod]
    public async Task OpenFailure_ThenFixed_NextCallOpens()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteBasic(area, solution: false);
        area.Restore("App/App.csproj");
        using SemanticServer server = area.StartServer(new SemanticRootSpec("late", "Basic.slnx"));

        McpException error = await Assert.ThrowsExactlyAsync<McpException>(() => FindTarget(server, "late"));
        bool loadedAfterFailure = server.Cache.IsLoaded("late");
        int openCountAfterFailure = server.Cache.OpenCount("late");
        area.Write("Basic.slnx", CodeSemanticFixtures.Slnx("Lib/Lib.csproj", "App/App.csproj"));
        JsonNode second = await FindTarget(server, "late");

        StringAssert.Contains(error.Message, "late");
        Assert.IsFalse(loadedAfterFailure);
        Assert.AreEqual(1, openCountAfterFailure);
        SemanticAssert.AreSame(CodeSemanticFixtures.ExpectedBasic(), second);
        Assert.AreEqual(2, server.Cache.OpenCount("late"));
        Assert.IsTrue(server.Cache.IsLoaded("late"));
    }

    [TestMethod]
    public async Task OneOfTwoWaitersCancelled_OtherGetsResult()
    {
        (SemanticWorkArea area, SemanticServer server) = StartBasic();
        using (area)
        using (server)
        {
            TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
            server.Cache.OpenGate = (_, token) => release.Task.WaitAsync(token);
            using CancellationTokenSource first = new();
            using CancellationTokenSource second = new();

            Task<JsonNode> callA = FindTarget(server, cancellationToken: first.Token);
            Task<JsonNode> callB = FindTarget(server, cancellationToken: second.Token);
            await SemanticAssert.WaitUntilAsync(() => server.Cache.WaiterCount("main") == 2, "two waiters");
            await first.CancelAsync();
            await SemanticAssert.WaitUntilAsync(() => server.Cache.WaiterCount("main") == 1, "one waiter");
            release.SetResult();
            JsonNode response = await callB;

            await Assert.ThrowsAsync<OperationCanceledException>(() => callA);
            SemanticAssert.AreSame(CodeSemanticFixtures.ExpectedBasic(), response);
            Assert.AreEqual(1, server.Cache.OpenCount("main"));
        }
    }

    [TestMethod]
    public async Task AllWaitersCancelled_OpenStopsAndNextCallReopens()
    {
        (SemanticWorkArea area, SemanticServer server) = StartBasic();
        using (area)
        using (server)
        {
            TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            server.Cache.OpenGate = (_, _) =>
            {
                started.TrySetResult();
                return Task.CompletedTask;
            };
            using CancellationTokenSource cancel = new();

            Task<JsonNode> call = FindTarget(server, cancellationToken: cancel.Token);
            await started.Task.WaitAsync(TimeSpan.FromSeconds(30));
            await cancel.CancelAsync();
            await Assert.ThrowsAsync<OperationCanceledException>(() => call);
            await SemanticAssert.WaitUntilAsync(() => server.Cache.OpenEndCount("main") == 1, "cancelled open to end");

            Assert.IsFalse(server.Cache.IsLoaded("main"));
            Assert.AreEqual(1, server.Cache.OpenCount("main"));
            JsonNode retry = await FindTarget(server);
            SemanticAssert.AreSame(CodeSemanticFixtures.ExpectedBasic(), retry);
            Assert.AreEqual(2, server.Cache.OpenCount("main"));
            Assert.IsTrue(server.Cache.IsLoaded("main"));
        }
    }

    [TestMethod]
    public async Task NewFileUnderProjectBinObj_DoesNotReopen()
    {
        (SemanticWorkArea area, SemanticServer server) = StartBasic();
        using (area)
        using (server)
        {
            await FindTarget(server);
            area.Write("Lib/obj/Created.cs", CodeSemanticFixtures.Lines("namespace Fx.Lib;", "", "public static class Created { public static int Go() => Api.Target(10); }"));
            area.Write("Lib/bin/Created2.cs", CodeSemanticFixtures.Lines("namespace Fx.Lib;", "", "public static class Created2 { public static int Go() => Api.Target(10); }"));

            JsonNode second = await FindTarget(server);

            SemanticAssert.AreSame(CodeSemanticFixtures.ExpectedBasic(), second);
            Assert.AreEqual(1, server.Cache.OpenCount("main"));
        }
    }

    [TestMethod]
    public async Task MissingLinkedFile_OpensWithoutErrorAndNoReopen()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteLink(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("link", "Link.slnx"));

        JsonNode first = await server.FindAsync("link", "Lib/Api.cs", 5, 23);
        JsonNode second = await server.FindAsync("link", "Lib/Api.cs", 5, 23);

        foreach (JsonNode response in new[] { first, second })
        {
            Assert.AreEqual(1, response["total"]!.GetValue<int>());
            Assert.AreEqual("Shared/Existing.cs", SemanticAssert.FilesText(response));
        }

        Assert.AreEqual(1, server.Cache.OpenCount("link"));
    }

    [TestMethod]
    public async Task LinkedFileOutsideProjectFolder_AppearsAndDisappears()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteLink(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("link", "Link.slnx"));

        await server.FindAsync("link", "Lib/Api.cs", 5, 23);
        area.Write("Shared/Late.cs", CodeSemanticFixtures.LinkedUseSource("Late", 2));
        JsonNode appeared = await server.FindAsync("link", "Lib/Api.cs", 5, 23);
        int openCountAfterAppear = server.Cache.OpenCount("link");
        area.Delete("Shared/Late.cs");
        JsonNode gone = await server.FindAsync("link", "Lib/Api.cs", 5, 23);

        Assert.AreEqual(2, appeared["total"]!.GetValue<int>());
        Assert.AreEqual("Shared/Existing.cs, Shared/Late.cs", SemanticAssert.FilesText(appeared));
        StringAssert.Contains(appeared.ToJsonString(), "Api.Target(2)");
        Assert.AreEqual(1, openCountAfterAppear);
        Assert.AreEqual(1, gone["total"]!.GetValue<int>());
        Assert.AreEqual("Shared/Existing.cs", SemanticAssert.FilesText(gone));
        Assert.AreEqual(2, server.Cache.OpenCount("link"));
    }

    [TestMethod]
    public async Task DeletedLinkedFileThatExistedAtOpen_IsGone()
    {
        using SemanticWorkArea area = new();
        CodeSemanticFixtures.WriteLink(area);
        using SemanticServer server = area.StartServer(new SemanticRootSpec("link", "Link.slnx"));

        await server.FindAsync("link", "Lib/Api.cs", 5, 23);
        area.Delete("Shared/Existing.cs");
        JsonNode second = await server.FindAsync("link", "Lib/Api.cs", 5, 23);

        Assert.AreEqual(0, second["total"]!.GetValue<int>());
        Assert.AreEqual(0, second["files"]!.AsArray().Count);
    }

    [TestMethod]
    public async Task DocumentLockedAtOpen_IsReadAgainOnNextCall()
    {
        (SemanticWorkArea area, SemanticServer server) = StartBasic();
        using (area)
        using (server)
        {
            using (new FileStream(area.FullPath("App/Caller.cs"), FileMode.Open, FileAccess.Read, FileShare.None))
                await FindTarget(server);

            JsonNode second = await FindTarget(server);
            JsonNode info = await server.InfoAsync("main", "App/Caller.cs", 5, name: "Call");

            SemanticAssert.AreSame(CodeSemanticFixtures.ExpectedBasic(), second);
            StringAssert.Contains(info["display"]!.GetValue<string>(), "Call");
            Assert.AreEqual(1, server.Cache.OpenCount("main"));
        }
    }

    [TestMethod]
    public async Task DocumentOver100MiB_IsSkippedAndReadWhenShrunk()
    {
        (SemanticWorkArea area, SemanticServer server) = StartBasic();
        using (area)
        using (server)
        {
            const string bigSource = "namespace Fx.Lib;\n\npublic static class Big\n{\n    public static int Run() => Api.Target(9);\n}\n";
            string bigPath = area.Write("Lib/Big.cs", bigSource);
            using (FileStream stream = new(bigPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
                stream.SetLength(104857601);

            JsonNode first = await FindTarget(server);
            JsonNode second = await FindTarget(server);
            area.Touch("Lib/Big.cs", bigSource);
            JsonNode third = await FindTarget(server);

            SemanticAssert.AreSame(CodeSemanticFixtures.ExpectedBasic(), first);
            SemanticAssert.AreSame(CodeSemanticFixtures.ExpectedBasic(), second);
            Assert.AreEqual(5, third["total"]!.GetValue<int>());
            StringAssert.Contains(SemanticAssert.FilesText(third), "Lib/Big.cs");
            Assert.AreEqual(1, server.Cache.OpenCount("main"));
        }
    }

    [TestMethod]
    public async Task NonUtf8DocumentWithoutBom_RefreshReadsSameTextAsOpen()
    {
        using SemanticWorkArea area = new();
        area.Write("E.slnx", CodeSemanticFixtures.Slnx("P/P.csproj"));
        area.Write("P/P.csproj", CodeSemanticFixtures.Csproj());
        area.Write("P/A.cs", CodeSemanticFixtures.Lines("public static class A", "{", "    public static void M() { }", "}"));
        byte[] bytes = CodePagesEncodingProvider.Instance.GetEncoding(949)!.GetBytes(
            CodeSemanticFixtures.Lines("public static class B", "{", "    public static void N() { var s = \"한글한글\"; A.M(); }", "}"));
        area.TouchBytes("P/B.cs", bytes);
        area.Restore("E.slnx");
        using SemanticServer server = area.StartServer(new SemanticRootSpec("e", "E.slnx"));

        JsonNode first = await server.FindAsync("e", "P/A.cs", 3, 24);
        area.TouchBytes("P/B.cs", bytes);
        JsonNode second = await server.FindAsync("e", "P/A.cs", 3, 24);

        Assert.AreEqual(1, first["total"]!.GetValue<int>());
        Assert.AreEqual("P/B.cs", SemanticAssert.FilesText(first));
        SemanticAssert.AreSame(first, second);
        Assert.AreEqual(1, server.Cache.OpenCount("e"));
    }
}

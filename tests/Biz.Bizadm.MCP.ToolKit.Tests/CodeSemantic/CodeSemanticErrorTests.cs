using Biz.Bizadm.MCP.ToolKit.CodeSemantic;
using Microsoft.CodeAnalysis.MSBuild;
using ModelContextProtocol;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeSemantic;

/// <summary>공통 오류 표의 조건마다 <c>code_symbol_info</c>와 <c>code_find_references</c>가 <see cref="McpException"/>과 기대 메시지를 돌려주는지 본다.</summary>
[TestClass]
public sealed class CodeSemanticErrorTests
{
    private const string Missing = "missing";

    private static readonly string[] RegisteredNames = ["main", "link", "multi", "at", "empty", Missing];

    private static readonly List<SemanticWorkArea> s_areas = [];
    private static SemanticServer? s_server;
    private static string? s_missingOpenMessage;

    [ClassInitialize]
    public static async Task InitializeAsync(TestContext context)
    {
        SemanticWorkArea main = Track();
        CodeSemanticFixtures.WriteStray(main);
        main.Restore("Basic.slnx");
        main.Restore("Extra/Extra.csproj");

        SemanticWorkArea link = Track();
        CodeSemanticFixtures.WriteLink(link);

        SemanticWorkArea multi = Track();
        CodeSemanticFixtures.WriteMulti(multi);

        SemanticWorkArea at = Track();
        CodeSemanticFixtures.WriteAt(at);

        SemanticWorkArea empty = Track();
        empty.Write("Empty.slnx", CodeSemanticFixtures.Lines("<Solution>", "</Solution>"));

        SemanticWorkArea missing = Track();
        string missingSolution = missing.FullPath("Nope.slnx");
        using (MSBuildWorkspace workspace = MSBuildWorkspace.Create())
        {
            try
            {
                await workspace.OpenSolutionAsync(missingSolution);
            }
            catch (Exception ex)
            {
                s_missingOpenMessage = ex.Message;
            }
        }

        Assert.IsNotNull(s_missingOpenMessage);
        s_server = new SemanticServer(
        [
            Root("main", main, "Basic.slnx"),
            Root("link", link, "Link.slnx"),
            Root("multi", multi, "Multi.slnx"),
            Root("at", at, "At.slnx"),
            Root("empty", empty, "Empty.slnx"),
            Root(Missing, missing, "Nope.slnx"),
        ]);
    }

    [ClassCleanup]
    public static void Cleanup()
    {
        s_server?.Dispose();
        foreach (SemanticWorkArea area in s_areas)
            area.Dispose();
    }

    private static SemanticWorkArea Track()
    {
        SemanticWorkArea area = new();
        s_areas.Add(area);
        return area;
    }

    private static CodeSemanticRoot Root(string name, SemanticWorkArea area, string solution)
        => new() { Name = name, SolutionPath = area.FullPath(solution) };

    private static object?[] Row(string? root, string? path, int? line, int? column, string? name, params string[] required)
        => [root, path, line, column, name, required];

    public static IEnumerable<object?[]> Rows()
    {
        const string three = "Lib/Three.cs";

        foreach (string? root in new string?[] { null, string.Empty })
            yield return Row(root, three, 1, 1, null, RegisteredNames);

        yield return Row("nope", three, 1, 1, null, ["nope", .. RegisteredNames]);

        foreach (string? path in new string?[] { null, string.Empty })
            yield return Row("main", path, 1, 1, null);

        string[] badPaths = ["C:/x/a.cs", "C:\\x\\a.cs", "../a.cs", "sub/../a.cs", "..\\a.cs", "sub./a.cs", "sub /a.cs", " ", "/"];
        foreach (string path in badPaths)
            yield return Row("main", path, 1, 1, null, path);

        yield return Row("main", "Lib/Lib.csproj", 1, 1, null, "Lib/Lib.csproj");

        yield return Row("main", "Lib/Nope.cs", 1, 1, null, "Lib/Nope.cs");
        yield return Row("main", "Stray/Stray.cs", 1, 1, null, "Stray/Stray.cs");
        yield return Row("link", "Shared/Late.cs", 1, 1, null, "Shared/Late.cs");

        yield return Row("main", three, null, 1, null);
        foreach (int line in new[] { 0, -1, 1000 })
            yield return Row("main", three, line, 1, null, line.ToString(), "3");

        yield return Row("main", three, 1, 1, "A");
        yield return Row("main", three, 1, null, null);

        foreach (int column in new[] { 0, 8, -3 })
            yield return Row("main", three, 1, column, null, column.ToString(), "7");

        yield return Row("main", three, 1, null, "Nope", "Nope", "1");
        yield return Row("multi", "Mt/Over.cs", 22, null, "Nope", "Nope", "22");
        yield return Row("multi", "Mt/Over.cs", 22, null, "Foo", "Foo", "22", "39", "49");

        yield return Row("main", three, 2, 1, null, "2", "1");
        yield return Row("at", "Lib/At.cs", 11, null, "Nope", "11", "Nope");

        yield return Row(Missing, "Lib/Api.cs", 1, 1, null, Missing);
        yield return Row("empty", "Lib/Api.cs", 1, 1, null, "empty");
    }

    [TestMethod]
    [DynamicData(nameof(Rows))]
    public async Task Tools_FailWithMcpExceptionAndExpectedMessage(string? root, string? path, int? line, int? column, string? name, string[] required)
    {
        SemanticServer server = s_server!;
        List<string> expected = [.. required];
        if (root == Missing)
            expected.Add(s_missingOpenMessage!);

        McpException info = await Assert.ThrowsExactlyAsync<McpException>(() => server.InfoAsync(root, path, line, column, name));
        McpException find = await Assert.ThrowsExactlyAsync<McpException>(() => server.FindAsync(root, path, line, column, name));

        foreach (string text in expected)
        {
            StringAssert.Contains(info.Message, text, StringComparison.Ordinal, $"info: {info.Message}");
            StringAssert.Contains(find.Message, text, StringComparison.Ordinal, $"find: {find.Message}");
        }
    }
}

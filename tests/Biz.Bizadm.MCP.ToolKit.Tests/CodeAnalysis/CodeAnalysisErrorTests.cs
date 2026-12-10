using System.Text;

using ModelContextProtocol;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeAnalysis;

[TestClass]
public sealed class CodeAnalysisErrorTests
{
    private const string Outline = "outline";
    private const string Find = "find";

    private static readonly string[] SizeLimitForms = ["5242880", "5,242,880", "5MiB", "5 MiB"];
    private static readonly string[] CharLimitForms = ["50000", "50,000"];

    private static object?[] Row(string tool, string? root, string? path, string? name, string[] all, string[]? anyOf = null)
        => [tool, root, path, name, all, anyOf];

    public static IEnumerable<object?[]> Rows()
    {
        string[] registered = ["main", "second"];

        foreach (string? root in new string?[] { null, string.Empty })
        {
            yield return Row(Outline, root, "a.cs", null, registered);
            yield return Row(Find, root, null, "A", registered);
        }

        string[] unknown = ["nope", "main", "second"];
        yield return Row(Outline, "nope", "a.cs", null, unknown);
        yield return Row(Find, "nope", null, "A", unknown);

        string[] badPaths = ["C:/x/a.cs", "C:\\x\\a.cs", "../a.cs", "sub/../a.cs", "..\\a.cs", "sub./a.cs", "sub /a.cs", " ", "/"];
        foreach (string path in badPaths)
        {
            yield return Row(Outline, "main", path, null, [path]);
            yield return Row(Find, "main", path, "A", [path]);
        }

        yield return Row(Outline, "main", null, null, []);
        yield return Row(Outline, "main", string.Empty, null, []);

        yield return Row(Outline, "main", "missing.cs", null, ["missing.cs"]);
        yield return Row(Outline, "main", "sub", null, ["sub"]);
        yield return Row(Find, "main", "missing", "A", ["missing"]);
        yield return Row(Find, "main", "sub/missing.cs", "A", ["sub/missing.cs"]);
        yield return Row(Outline, "main", "note.txt", null, ["note.txt"]);
        yield return Row(Find, "main", "note.txt", "A", ["note.txt"]);

        yield return Row(Outline, "main", "big.cs", null, ["big.cs"], SizeLimitForms);
        yield return Row(Outline, "main", "huge.cs", null, ["huge.cs"], CharLimitForms);

        yield return Row(Find, "main", null, null, []);
        yield return Row(Find, "main", null, string.Empty, []);
    }

    private static TempCodeRoot CreateFixture(string? path)
    {
        TempCodeRoot root = new();
        root.Write("a.cs", "class A { }");
        root.Write("sub/x.cs", "class X { }");
        root.Write("note.txt", "text");
        if (path == "big.cs")
            root.WriteSized("big.cs", CodeAnalysisTestSupport.SizeLimit + 1);
        if (path == "huge.cs")
        {
            StringBuilder text = new("class H\n{\n");
            for (int i = 1; i <= 1000; i++)
                text.Append("    public int F").Append(i.ToString("D4")).Append(";\n");
            text.Append("}\n");
            root.Write("huge.cs", text.ToString());
        }

        return root;
    }

    [TestMethod]
    [DynamicData(nameof(Rows))]
    public void ToolFailsWithMcpExceptionAndExpectedMessage(string tool, string? rootName, string? path, string? name, string[] required, string[]? anyOf)
    {
        using TempCodeRoot main = CreateFixture(path);
        using TempCodeRoot second = new();
        var instance = CodeAnalysisTestSupport.CreateTool(("main", main.FullPath, null), ("second", second.FullPath, null));

        McpException ex = Assert.ThrowsExactly<McpException>(() => _ = tool == Outline
            ? instance.Outline(rootName, path)
            : instance.FindDeclarations(rootName, name, path));

        foreach (string expected in required)
            StringAssert.Contains(ex.Message, expected);
        if (anyOf is not null)
            Assert.IsTrue(anyOf.Any(form => ex.Message.Contains(form, StringComparison.Ordinal)), ex.Message);
    }
}

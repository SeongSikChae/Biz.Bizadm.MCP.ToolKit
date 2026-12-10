using System.Text;
using System.Text.Json.Nodes;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ModelContextProtocol;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeAnalysis;

[TestClass]
public sealed class CodeOutlineTests
{
    private static JsonObject OutlineOf(TempCodeRoot root, string relative, string text)
    {
        root.Write(relative, text);
        return CodeAnalysisTestSupport.Parse(root.CreateTool().Outline("main", relative)).AsObject();
    }

    private static bool IsDeclaration(SyntaxNode node)
        => node is MemberDeclarationSyntax and not (GlobalStatementSyntax or IncompleteMemberSyntax);

    [TestMethod]
    public void Outline_MatchesSyntaxTreeStructure()
    {
        using TempCodeRoot root = new();
        string[] topKinds = ["NamespaceDeclaration", "FileScopedNamespaceDeclaration"];
        (string File, string Text)[] cases = [("Kinds.cs", CodeAnalysisTestSupport.KindsSource), ("Scoped.cs", CodeAnalysisTestSupport.ScopedSource)];

        for (int i = 0; i < cases.Length; i++)
        {
            JsonObject outline = OutlineOf(root, cases[i].File, cases[i].Text);

            SyntaxTree tree = CSharpSyntaxTree.ParseText(cases[i].Text);
            List<(int, string, int)> expected = [.. tree.GetRoot().DescendantNodes().Where(IsDeclaration).Select(n =>
                (n.Ancestors().Count(IsDeclaration), n.Kind().ToString(), tree.GetLineSpan(n.Span).StartLinePosition.Line + 1))];
            List<(int, string, int)> actual = [.. CodeAnalysisTestSupport.Flatten(outline["declarations"]!.AsArray())
                .Select(e => (e.Depth, (string)e.Item["kind"]!, (int)e.Item["line"]!))];

            CollectionAssert.AreEqual(expected, actual, cases[i].File);
            JsonArray top = outline["declarations"]!.AsArray();
            Assert.HasCount(1, top);
            Assert.AreEqual(topKinds[i], (string?)top[0]!["kind"]);
        }
    }

    [TestMethod]
    public void Outline_LinesAndParseErrors_MatchTree()
    {
        using TempCodeRoot root = new();
        JsonObject kinds = OutlineOf(root, "Kinds.cs", CodeAnalysisTestSupport.KindsSource);
        SyntaxTree tree = CSharpSyntaxTree.ParseText(CodeAnalysisTestSupport.KindsSource);

        Assert.AreEqual(tree.GetText().Lines.Count, (int)kinds["lines"]!);
        Assert.AreEqual(tree.GetDiagnostics().Count(d => d.Severity == DiagnosticSeverity.Error), (int)kinds["parseErrors"]!);
        Assert.AreEqual(42, (int)kinds["lines"]!);
        Assert.AreEqual(0, (int)kinds["parseErrors"]!);
    }

    [TestMethod]
    public void Outline_SyntaxErrorFile_ReportsParseErrors()
    {
        using TempCodeRoot root = new();
        const string text = "class A { void M( { }";
        JsonObject outline = OutlineOf(root, "broken.cs", text);
        SyntaxTree tree = CSharpSyntaxTree.ParseText(text);

        Assert.AreEqual(tree.GetDiagnostics().Count(d => d.Severity == DiagnosticSeverity.Error), (int)outline["parseErrors"]!);
        Assert.IsGreaterThanOrEqualTo(1, (int)outline["parseErrors"]!);
        Assert.AreEqual(tree.GetText().Lines.Count, (int)outline["lines"]!);
    }

    [TestMethod]
    public void Outline_SameForThreeEncodings()
    {
        using TempCodeRoot root = new();
        const string text = "// 한글 주석\nclass 가나 { }\n";
        (string File, Encoding Encoding)[] cases =
        [
            ("plain.cs", new UTF8Encoding(false)),
            ("bom8.cs", new UTF8Encoding(true)),
            ("bom16.cs", new UnicodeEncoding(false, true)),
        ];
        foreach ((string file, Encoding encoding) in cases)
            root.WriteBytes(file, [.. encoding.GetPreamble(), .. encoding.GetBytes(text)]);

        var tool = root.CreateTool();
        JsonObject[] outlines = [.. cases.Select(c => CodeAnalysisTestSupport.Parse(tool.Outline("main", c.File)).AsObject())];
        foreach (JsonObject outline in outlines)
            outline.Remove("path");

        Assert.IsTrue(JsonNode.DeepEquals(outlines[0], outlines[1]));
        Assert.IsTrue(JsonNode.DeepEquals(outlines[0], outlines[2]));
        Assert.AreEqual("가나", (string?)outlines[0]["declarations"]![0]!["name"]);
        Assert.AreEqual("ClassDeclaration", (string?)outlines[0]["declarations"]![0]!["kind"]);
    }

    [TestMethod]
    public void Outline_IncludesPrivateAndImplicitPrivateMembers()
    {
        using TempCodeRoot root = new();
        JsonObject outline = OutlineOf(root, "Kinds.cs", CodeAnalysisTestSupport.KindsSource);

        string[] names = [.. CodeAnalysisTestSupport.Flatten(outline["declarations"]!.AsArray())
            .Where(e => (string?)e.Item["kind"] == "ClassDeclaration" && (string?)e.Item["name"] == "Alpha")
            .SelectMany(e => e.Item["members"]!.AsArray().Select(m => (string)m!["name"]!))];

        CollectionAssert.Contains(names, "_field");
        CollectionAssert.Contains(names, "implicitPrivate");
    }

    private static readonly (int Depth, string Kind, string? Name, int Line, int EndLine)[] KindsExpected =
    [
        (0, "NamespaceDeclaration", "Outer.Inner", 2, 41),
        (1, "ClassDeclaration", "Alpha", 5, 27),
        (2, "FieldDeclaration", "_field", 9, 9),
        (2, "FieldDeclaration", "implicitPrivate", 10, 10),
        (2, "EventFieldDeclaration", "Raised", 11, 11),
        (2, "EventDeclaration", "Custom", 12, 12),
        (2, "PropertyDeclaration", "Prop", 13, 13),
        (2, "IndexerDeclaration", null, 14, 14),
        (2, "ConstructorDeclaration", "Alpha", 15, 15),
        (2, "DestructorDeclaration", null, 16, 16),
        (2, "MethodDeclaration", "Method", 17, 19),
        (2, "OperatorDeclaration", null, 20, 20),
        (2, "ConversionOperatorDeclaration", null, 21, 21),
        (2, "DelegateDeclaration", "Callback", 22, 22),
        (2, "ClassDeclaration", "Nested", 23, 26),
        (3, "MethodDeclaration", "Deep", 25, 25),
        (1, "StructDeclaration", "Beta", 28, 28),
        (1, "InterfaceDeclaration", "IGamma", 29, 29),
        (2, "MethodDeclaration", "Do", 29, 29),
        (1, "EnumDeclaration", "Delta", 30, 30),
        (2, "EnumMemberDeclaration", "One", 30, 30),
        (2, "EnumMemberDeclaration", "Two", 30, 30),
        (1, "RecordDeclaration", "Eps", 31, 31),
        (1, "RecordStructDeclaration", "Zeta", 32, 32),
        (1, "ClassDeclaration", "Ext", 33, 39),
        (2, "ExtensionBlockDeclaration", string.Empty, 35, 38),
        (3, "MethodDeclaration", "IsEmpty", 37, 37),
        (1, "UnionDeclaration", "Pet", 40, 40),
    ];

    [TestMethod]
    public void Outline_KindNameAndLines_MatchRoslyn()
    {
        using TempCodeRoot root = new();
        HashSet<string> seenKinds = [];

        JsonObject kinds = OutlineOf(root, "Kinds.cs", CodeAnalysisTestSupport.KindsSource);
        List<(int Depth, JsonObject Item)> actual = CodeAnalysisTestSupport.Flatten(kinds["declarations"]!.AsArray());
        Assert.HasCount(KindsExpected.Length, actual);
        for (int i = 0; i < KindsExpected.Length; i++)
        {
            (int depth, string kind, string? name, int line, int endLine) = KindsExpected[i];
            JsonObject item = actual[i].Item;
            string label = $"#{i} {kind}";
            Assert.AreEqual(depth, actual[i].Depth, label);
            Assert.AreEqual(kind, (string?)item["kind"], label);
            if (name is not null)
                Assert.AreEqual(name, (string?)item["name"], label);
            Assert.IsNotNull((string?)item["name"], label);
            Assert.AreEqual(line, (int)item["line"]!, label);
            Assert.AreEqual(endLine, (int)item["endLine"]!, label);
            seenKinds.Add(kind);
        }

        JsonObject scoped = OutlineOf(root, "Scoped.cs", CodeAnalysisTestSupport.ScopedSource);
        List<(int Depth, JsonObject Item)> scopedItems = CodeAnalysisTestSupport.Flatten(scoped["declarations"]!.AsArray());
        Assert.HasCount(2, scopedItems);
        Assert.AreEqual("FileScopedNamespaceDeclaration", (string?)scopedItems[0].Item["kind"]);
        Assert.AreEqual("FS.Sub", (string?)scopedItems[0].Item["name"]);
        Assert.AreEqual(1, (int)scopedItems[0].Item["line"]!);
        Assert.AreEqual(3, (int)scopedItems[0].Item["endLine"]!);
        Assert.AreEqual("ClassDeclaration", (string?)scopedItems[1].Item["kind"]);
        Assert.AreEqual("K", (string?)scopedItems[1].Item["name"]);
        Assert.AreEqual(3, (int)scopedItems[1].Item["line"]!);
        Assert.AreEqual(3, (int)scopedItems[1].Item["endLine"]!);
        seenKinds.Add("FileScopedNamespaceDeclaration");

        Assert.HasCount(22, seenKinds);
    }

    [TestMethod]
    public void Outline_StartLineIncludesAttributesNotDocComment()
    {
        using TempCodeRoot root = new();
        JsonObject kinds = OutlineOf(root, "Kinds.cs", CodeAnalysisTestSupport.KindsSource);
        JsonObject alpha = CodeAnalysisTestSupport.Flatten(kinds["declarations"]!.AsArray())
            .Single(e => (string?)e.Item["kind"] == "ClassDeclaration" && (string?)e.Item["name"] == "Alpha").Item;
        Assert.AreEqual(5, (int)alpha["line"]!);
        Assert.AreEqual(27, (int)alpha["endLine"]!);

        string documented = CodeAnalysisTestSupport.Lines("class D", "{", "    /// <summary>m</summary>", "    public void M() { }", "}");
        JsonObject outline = OutlineOf(root, "D.cs", documented);
        JsonObject method = CodeAnalysisTestSupport.Flatten(outline["declarations"]!.AsArray()).Single(e => (string?)e.Item["name"] == "M").Item;
        Assert.AreEqual(4, (int)method["line"]!);
        Assert.AreEqual(4, (int)method["endLine"]!);
    }

    [TestMethod]
    [DataRow("member", "[Obsolete(\"y\")]\npublic static async Task<int> M<T>(int a, T b) where T : class\n{ }", "MethodDeclaration", "M", "public static async Task<int> M<T>(int a, T b) where T : class")]
    [DataRow("member", "public C() : base() { }", "ConstructorDeclaration", "C", "public C() : base()")]
    [DataRow("member", "~C() { }", "DestructorDeclaration", null, "~C()")]
    [DataRow("member", "public static implicit operator int(C c) { return 1; }", "ConversionOperatorDeclaration", null, "public static implicit operator int(C c)")]
    [DataRow("member", "public int Twice(int x) => x * 2;", "MethodDeclaration", "Twice", "public int Twice(int x)")]
    [DataRow("member", "public static C operator +(C x, C y) => x;", "OperatorDeclaration", null, "public static C operator +(C x, C y)")]
    [DataRow("member", "public int P { get; set; } = 5;", "PropertyDeclaration", "P", "public int P")]
    [DataRow("member", "public int this[int i] { get { return i; } }", "IndexerDeclaration", null, "public int this[int i]")]
    [DataRow("member", "public event Action Ev { add { } remove { } }", "EventDeclaration", "Ev", "public event Action Ev")]
    [DataRow("top", "public sealed class C<T> : Base, IX where T : class\n{ }", "ClassDeclaration", "C", "public sealed class C<T> : Base, IX where T : class")]
    [DataRow("top", "namespace A.B { }", "NamespaceDeclaration", "A.B", "namespace A.B")]
    [DataRow("top", "enum E { A = 1, B }", "EnumDeclaration", "E", "enum E")]
    [DataRow("top", "interface I { void M(); }", "InterfaceDeclaration", "I", "interface I")]
    [DataRow("top", "public record R2(int X) { }", "RecordDeclaration", "R2", "public record R2(int X)")]
    [DataRow("member", "extension(string s) { }", "ExtensionBlockDeclaration", "", "extension(string s)")]
    [DataRow("member", "private int _x = 5;", "FieldDeclaration", "_x", "private int _x")]
    [DataRow("member", "public static readonly string[] Arr = [\"a\"];", "FieldDeclaration", "Arr", "public static readonly string[] Arr")]
    [DataRow("member", "int f;", "FieldDeclaration", "f", "int f")]
    [DataRow("member", "public event Action Ev2;", "EventFieldDeclaration", "Ev2", "public event Action Ev2")]
    [DataRow("member", "public abstract void Abs(int x);", "MethodDeclaration", "Abs", "public abstract void Abs(int x)")]
    [DataRow("member", "public delegate void D(int x);", "DelegateDeclaration", "D", "public delegate void D(int x)")]
    [DataRow("top", "public record R(int X);", "RecordDeclaration", "R", "public record R(int X)")]
    [DataRow("top", "public record struct RS(int X);", "RecordStructDeclaration", "RS", "public record struct RS(int X)")]
    [DataRow("top", "namespace F.G;", "FileScopedNamespaceDeclaration", "F.G", "namespace F.G")]
    [DataRow("top", "enum E { A = 1, B }", "EnumMemberDeclaration", "A", "A = 1")]
    [DataRow("top", "enum E { A = 1, B }", "EnumMemberDeclaration", "B", "B")]
    [DataRow("top", "[Obsolete(\"x\")]\npublic static class S\n{ }", "ClassDeclaration", "S", "public static class S")]
    public void Outline_Signature_CutsAtEndCriteria(string context, string declaration, string kind, string? name, string expected)
    {
        using TempCodeRoot root = new();
        string source = context == "member" ? $"class W\n{{\n{declaration}\n}}\n" : declaration + "\n";
        JsonObject outline = OutlineOf(root, "s.cs", source);

        Assert.AreEqual(0, (int)outline["parseErrors"]!, source);
        JsonObject item = CodeAnalysisTestSupport.Flatten(outline["declarations"]!.AsArray())
            .First(e => (string?)e.Item["kind"] == kind && (name is null || (string?)e.Item["name"] == name)).Item;

        Assert.AreEqual(expected, (string?)item["signature"]);
        Assert.DoesNotContain("[Obsolete", (string)item["signature"]!);
    }

    [TestMethod]
    public void Outline_Signature_CoversAllSixEndCriteria()
    {
        using TempCodeRoot root = new();
        string source = CodeAnalysisTestSupport.Lines(
            "class C",
            "{",
            "    public void Body() { }",
            "    public int Expr(int x) => x;",
            "    public int Accessors { get; set; }",
            "    private int _init = 5;",
            "    int plain;",
            "}");
        JsonObject outline = OutlineOf(root, "six.cs", source);
        Dictionary<string, string> signatures = CodeAnalysisTestSupport.Flatten(outline["declarations"]!.AsArray())
            .ToDictionary(e => (string)e.Item["name"]!, e => (string)e.Item["signature"]!);

        Assert.AreEqual("public void Body()", signatures["Body"]);
        Assert.AreEqual("public int Expr(int x)", signatures["Expr"]);
        Assert.AreEqual("public int Accessors", signatures["Accessors"]);
        Assert.AreEqual("class C", signatures["C"]);
        Assert.AreEqual("private int _init", signatures["_init"]);
        Assert.AreEqual("int plain", signatures["plain"]);
    }

    [TestMethod]
    public void Outline_Signature_KeepsParameterAttributesAndCollapsesWhitespace()
    {
        using TempCodeRoot root = new();
        string source = CodeAnalysisTestSupport.Lines(
            "class C",
            "{",
            "    public void M(",
            "        [FromBody] string a,",
            "        int  b = 3)",
            "    {",
            "    }",
            "}");
        JsonObject outline = OutlineOf(root, "P.cs", source);

        JsonObject method = CodeAnalysisTestSupport.Flatten(outline["declarations"]!.AsArray()).Single(e => (string?)e.Item["name"] == "M").Item;
        Assert.AreEqual("public void M( [FromBody] string a, int b = 3)", (string?)method["signature"]);
    }

    [TestMethod]
    public void Outline_DisabledIfBranch_ReportedInInactiveLines()
    {
        using TempCodeRoot root = new();
        string source = CodeAnalysisTestSupport.Lines(
            "class K",
            "{",
            "#if DEBUG",
            "    void OnlyDebug() { }",
            "    void AlsoDebug() { }",
            "#else",
            "    void OnlyRelease() { }",
            "#endif",
            "}");
        JsonObject outline = OutlineOf(root, "K.cs", source);

        string[] names = [.. outline["declarations"]![0]!["members"]!.AsArray().Select(m => (string)m!["name"]!)];
        CollectionAssert.AreEqual(new[] { "OnlyRelease" }, names);
        JsonArray inactive = outline["inactiveLines"]!.AsArray();
        Assert.HasCount(1, inactive);
        Assert.AreEqual(4, (int)inactive[0]!["line"]!);
        Assert.AreEqual(5, (int)inactive[0]!["endLine"]!);
    }

    [TestMethod]
    public void Outline_NoDirectives_OmitsInactiveLinesKey()
    {
        using TempCodeRoot root = new();
        JsonObject outline = OutlineOf(root, "Kinds.cs", CodeAnalysisTestSupport.KindsSource);

        Assert.IsFalse(outline.ContainsKey("inactiveLines"));
        CollectionAssert.AreEqual(new[] { "path", "lines", "parseErrors", "declarations" }, outline.Select(p => p.Key).ToArray());
    }

    [TestMethod]
    public void Outline_OverFileSizeLimit_Throws()
    {
        using TempCodeRoot root = new();
        root.WriteSized("big.cs", CodeAnalysisTestSupport.SizeLimit + 1);
        root.WriteSized("edge.cs", CodeAnalysisTestSupport.SizeLimit, "class A { }");
        var tool = root.CreateTool();

        McpException ex = Assert.ThrowsExactly<McpException>(() => tool.Outline("main", "big.cs"));
        StringAssert.Contains(ex.Message, "big.cs");
        StringAssert.Contains(ex.Message, "5242880");

        JsonObject edge = CodeAnalysisTestSupport.Parse(tool.Outline("main", "edge.cs")).AsObject();
        Assert.AreEqual("A", (string?)edge["declarations"]![0]!["name"]);
    }

    [TestMethod]
    public void Outline_OverResponseLimit_Throws()
    {
        using TempCodeRoot root = new();
        StringBuilder text = new("class H\n{\n");
        for (int i = 1; i <= 1000; i++)
            text.Append("    public int F").Append(i.ToString("D4")).Append(";\n");
        text.Append("}\n");
        root.Write("huge.cs", text.ToString());

        McpException ex = Assert.ThrowsExactly<McpException>(() => root.CreateTool().Outline("main", "huge.cs"));

        StringAssert.Contains(ex.Message, "huge.cs");
        StringAssert.Contains(ex.Message, "50000");
    }
}

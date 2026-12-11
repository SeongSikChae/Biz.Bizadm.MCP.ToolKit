using System.Text.Json.Nodes;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeSemantic;

/// <summary>시험 입력의 파일 묶음(FX-*). 모두 시험 코드 안의 글로 임시 폴더에 쓴다.</summary>
internal static class CodeSemanticFixtures
{
    public static string Lines(params string[] lines) => string.Join("\n", lines) + "\n";

    public static string Csproj(string properties = "", string items = "", string targetFramework = "<TargetFramework>net10.0</TargetFramework>")
        => Lines(
            "<Project Sdk=\"Microsoft.NET.Sdk\">",
            "  <PropertyGroup>",
            "    " + targetFramework,
            "    <Nullable>enable</Nullable>",
            properties.Length == 0 ? "" : "    " + properties,
            "  </PropertyGroup>",
            items.Length == 0 ? "" : "  " + items,
            "</Project>").Replace("\n\n", "\n");

    public static string Slnx(params string[] projects)
        => Lines(["<Solution>", .. projects.Select(p => $"  <Project Path=\"{p}\" />"), "</Solution>"]);

    public static string ProjectReference(string include) => $"<ItemGroup><ProjectReference Include=\"{include}\" /></ItemGroup>";

    /// <summary>FX-A에서 <c>Target(int)</c>를 부른 결과(R-A)</summary>
    public static JsonNode ExpectedBasic() => JsonNode.Parse("""
        {"total":4,"truncated":false,"files":[
          {"path":"App/Caller.cs","references":[{"line":5,"column":44,"text":"public static int Call() => Fx.Lib.Api.Target(5);"}]},
          {"path":"Lib/Use.cs","references":[
            {"line":7,"column":25,"text":"int first = Api.Target(1) + Api.Target(2);"},
            {"line":7,"column":41,"text":"int first = Api.Target(1) + Api.Target(2);"},
            {"line":8,"column":26,"text":"int second = Api.Target(3);"}]}],
         "excluded":{"outsideRoot":0,"generated":0,"metadata":0}}
        """)!;

    public const string BasicApiSource = """
        namespace Fx.Lib;

        /// <summary>
        /// Entry points.
        /// </summary>
        public static class Api
        {
            /// <summary>
            /// Returns <paramref name="value"/>   as is
            /// for <see cref="Api"/>.
            /// </summary>
            public static int Target(int value) => value;

            public static int Target(string value) => value.Length;

            public static int Unused() => 0;
        }

        public class Other
        {
            public int Target(int value) => value;
        }

        """;

    public const string BasicUseSource = """
        namespace Fx.Lib;

        public static class Use
        {
            public static int Run()
            {
                int first = Api.Target(1) + Api.Target(2);
                int second = Api.Target(3);
                int text = Api.Target("x");
                int other = new Other().Target(4);
                return first + second + text + other;
            }

            public static string Trimmed(string s) => s.Trim();
        }

        """;

    /// <summary>FX-A: <c>Basic.slnx</c>(Lib, App)와 <c>Extra</c> 프로젝트. 복원은 호출하는 쪽이 한다.</summary>
    public static void WriteBasic(SemanticWorkArea area, bool solution = true)
    {
        if (solution)
            area.Write("Basic.slnx", Slnx("Lib/Lib.csproj", "App/App.csproj"));
        area.Write("Lib/Lib.csproj", Csproj());
        area.Write("App/App.csproj", Csproj(items: ProjectReference(@"..\Lib\Lib.csproj")));
        area.Write("Extra/Extra.csproj", Csproj(items: ProjectReference(@"..\Lib\Lib.csproj")));
        area.Write("Lib/Api.cs", BasicApiSource);
        area.Write("Lib/Use.cs", BasicUseSource);
        area.Write("App/Caller.cs", Lines("namespace Fx.App;", "", "public static class Caller", "{", "    public static int Call() => Fx.Lib.Api.Target(5);", "}"));
        area.Write("Extra/Late.cs", Lines("namespace Fx.Extra;", "", "public static class Late", "{", "    public static int Call() => Fx.Lib.Api.Target(6);", "}"));
        area.Write("Lib/Three.cs", "class A\n{\n}");
    }

    /// <summary>FX-A를 쓰고 <c>Basic.slnx</c>와 <c>Extra</c>를 복원한다.</summary>
    public static void WriteAndRestoreBasic(SemanticWorkArea area)
    {
        WriteBasic(area);
        area.Restore("Basic.slnx");
        area.Restore("Extra/Extra.csproj");
    }

    public static SemanticRootSpec[] MainRoot => [new("main", "Basic.slnx")];

    /// <summary>FX-A에서 <c>Target(int)</c>를 <c>code_symbol_info</c>로 부른 결과</summary>
    public static JsonNode ExpectedTargetInfo() => JsonNode.Parse("""
        {"kind":"Method","display":"Fx.Lib.Api.Target(int)","definitions":[
          {"path":"Lib/Api.cs","line":12,"column":23,"text":"public static int Target(int value) => value;"}],
         "summary":"Returns value as is for T:Fx.Lib.Api.",
         "excluded":{"outsideRoot":0,"generated":0,"metadata":0}}
        """)!;

    /// <summary>FX-Stray: FX-A에 더해 어느 프로젝트 폴더에도 들지 않는 <c>Stray/Stray.cs</c>를 쓴다. 복원은 호출하는 쪽이 한다.</summary>
    public static void WriteStray(SemanticWorkArea area)
    {
        WriteBasic(area);
        area.Write("Stray/Stray.cs", Lines("namespace Fx.Stray;", "", "public static class Stray", "{", "}"));
    }

    /// <summary>FX-Case: 디스크의 폴더는 <c>Proj</c>이고 솔루션 파일은 프로젝트를 <c>proj/PROJ.csproj</c>로 적는다.</summary>
    public static void WriteCase(SemanticWorkArea area)
    {
        area.Write("Case.slnx", Slnx("proj/PROJ.csproj"));
        area.Write("Proj/Proj.csproj", Csproj());
        area.Write("Proj/Sub/Thing.cs", Lines("namespace Fx.CaseSol;", "", "public static class Thing", "{", "    public static int Value() => 1;", "}"));
        area.Write("Proj/Caller.cs", Lines("namespace Fx.CaseSol;", "", "public static class Caller", "{", "    public static int Get() => Thing.Value();", "}"));
        area.Restore("Case.slnx");
    }

    public const string DocSmallSource = """
        namespace Fx.Doc;

        public static class Small
        {
            /// <summary>Uses <c>x</c>,  <paramref name="p"/>
            /// and <see cref="T:System.String"/>.</summary>
            public static void M(int p) { }
        }

        """;

    public const string DocBrokenSource = """
        namespace Fx.Doc;

        public static class Broken
        {
            /// <summary>Returns true when a < b.</summary>
            public static bool Less(int a, int b) => a < b;
        }

        """;

    /// <summary>FX-Doc: 문서 주석 글이 50,000자를 넘는 <c>D/Big.cs</c>, 요약을 풀어 쓰는 <c>D/Small.cs</c>, 문서 주석 형식이 깨진 <c>D/Broken.cs</c></summary>
    public static void WriteDoc(SemanticWorkArea area)
    {
        area.Write("Doc.slnx", Slnx("D/D.csproj"));
        area.Write("D/D.csproj", Csproj());
        string words = string.Join(' ', Enumerable.Repeat("word", 100));
        List<string> big = ["namespace Fx.Doc;", "", "/// <summary>"];
        big.AddRange(Enumerable.Repeat("/// " + words, 120));
        big.AddRange(["/// </summary>", "public static class Big", "{", "}"]);
        area.Write("D/Big.cs", Lines([.. big]));
        area.Write("D/Small.cs", DocSmallSource);
        area.Write("D/Broken.cs", DocBrokenSource);
        area.Restore("Doc.slnx");
    }

    public const string CfgSource = """
        namespace Fx.Cfg;

        public static class Cfg
        {
            public static void Hit() { }

            public static void Run()
            {
        #if DEBUG
                Hit(); // debug-one
                Hit(); // debug-two
        #else
                Hit(); // release-one
        #endif
            }
        }

        """;

    /// <summary>FX-Cfg: <c>Cfg.slnx</c>와 <c>P/P.csproj</c>. <paramref name="restore"/>가 false면 복원하지 않는다.</summary>
    public static void WriteCfg(SemanticWorkArea area, bool restore = true)
    {
        area.Write("Cfg.slnx", Slnx("P/P.csproj"));
        area.Write("P/P.csproj", Csproj());
        area.Write("P/Cfg.cs", CfgSource);
        if (restore)
            area.Restore("Cfg.slnx");
    }

    public static void WriteDef(SemanticWorkArea area)
    {
        area.Write("Def.slnx", Slnx("P/P.csproj"));
        area.Write("P/P.csproj", Csproj());
        area.Write("P/Def.cs", """
            namespace Fx.Def;

            public static class Def
            {
                public static void Hit() { }

                public static void Run()
                {
                    Hit(); // always
            #if EXTRA
                    Hit(); // extra
            #endif
                }
            }

            """);
        area.Restore("Def.slnx");
    }

    public static void WriteBroken(SemanticWorkArea area)
    {
        area.Write("Broken.slnx", Slnx("Lib/Lib.csproj", "Bad/Bad.csproj"));
        area.Write("Lib/Lib.csproj", Csproj());
        area.Write("Lib/Api.cs", Lines(
            "namespace Fx.Lib;",
            "",
            "public static class Api",
            "{",
            "    public static int Target(int value) => value;",
            "}",
            "",
            "public static class Use",
            "{",
            "    public static int Run() => Api.Target(1);",
            "}"));
        area.Write("Bad/Bad.csproj", Lines("<Project Sdk=\"Microsoft.NET.Sdk\">", "  <PropertyGroup>", "    <TargetFramework>net10.0", "</Project>"));
        area.Write("Bad/Bad.cs", Lines("namespace Fx.Bad;", "", "public static class Bad", "{", "}"));
        area.Restore("Lib/Lib.csproj");
    }

    /// <summary>FX-Restore: 복원하지 않은 프로젝트가 패키지 형식을 쓴다.</summary>
    public static void WriteRestore(SemanticWorkArea area)
    {
        area.Write("Nr.slnx", Slnx("Nr/Nr.csproj"));
        area.Write("Nr/Nr.csproj", Csproj(items: "<ItemGroup><PackageReference Include=\"Humanizer.Core\" Version=\"2.14.1\" /></ItemGroup>"));
        area.Write("Nr/Use.cs", Lines(
            "using Humanizer;",
            "",
            "namespace Fx.Nr;",
            "",
            "public static class Local",
            "{",
            "    public static string Make() => \"HelloWorld\".Humanize();",
            "",
            "    public static string Again() => Make();",
            "}"));
    }

    public const string MultiSource = """
        namespace Fx.Mt;

        public static class A
        {
        #if NET10_0_OR_GREATER
            public static void Foo(int value) { }
        #endif
            public static void Foo(long value) { }
        #if !NET10_0_OR_GREATER
            public static void Qux(int value) { }
        #endif
            public static void Qux(long value) { }
            public static void Plain() { }
        }

        public static class U
        {
            public static void Twice() { A.Plain(); A.Plain(); }
        #if !NET10_0_OR_GREATER
            public static void OldOnly() { A.Plain(); }
        #endif
            public static void FooCalls() { A.Foo(1); A.Foo(1L); }
            public static void QuxCalls() { A.Qux(1); A.Qux(1L); }
        }

        """;

    public static void WriteMulti(SemanticWorkArea area)
    {
        area.Write("Multi.slnx", Slnx("Mt/Mt.csproj"));
        area.Write("Mt/Mt.csproj", Csproj(targetFramework: "<TargetFrameworks>net8.0;net10.0</TargetFrameworks>"));
        area.Write("Mt/Over.cs", MultiSource);
        area.Restore("Multi.slnx");
    }

    private static string ApiSource(string ns) => $"namespace Fx.{ns};\n\npublic static class Api\n{{\n    public static void Mark() {{ }}\n}}\n";

    public static void WriteOrd(SemanticWorkArea area)
    {
        area.Write("Ord.slnx", Slnx("O/O.csproj"));
        area.Write("O/O.csproj", Csproj());
        area.Write("O/Api.cs", ApiSource("Ord"));
        foreach ((string file, string cls) in new[] { ("B.cs", "ClsB"), ("Z.cs", "ClsZ"), ("_u.cs", "Cls_u"), ("a.cs", "Clsa") })
        {
            area.Write("O/" + file, Lines(
                "namespace Fx.Ord;",
                "",
                $"public static class {cls}",
                "{",
                "    public static void Run()",
                "    {",
                "        Api.Mark(); Api.Mark();",
                "        Api.Mark();",
                "    }",
                "}"));
        }

        area.Restore("Ord.slnx");
    }

    public static void WriteBulk(SemanticWorkArea area)
    {
        area.Write("Bulk.slnx", Slnx("B/B.csproj"));
        area.Write("B/B.csproj", Csproj());
        area.Write("B/Api.cs", ApiSource("Bulk"));
        List<string> lines = ["namespace Fx.Bulk;", "", "public static class Bulk", "{", "    public static void Run()", "    {"];
        lines.AddRange(Enumerable.Repeat("        Api.Mark();", 150));
        lines.AddRange(["    }", "}"]);
        area.Write("B/Bulk.cs", Lines([.. lines]));
        area.Restore("Bulk.slnx");
    }

    public static void WriteLong(SemanticWorkArea area)
    {
        area.Write("Long.slnx", Slnx("L/L.csproj"));
        area.Write("L/L.csproj", Csproj());
        area.Write("L/Api.cs", ApiSource("Long"));
        List<string> lines = ["namespace Fx.Long;", "", "public static class Long", "{", "    public static void Run()", "    {", "        // header", "        // header", "        // header"];
        lines.AddRange(Enumerable.Repeat("        Api.Mark(); // " + new string('x', 600), 90));
        lines.AddRange(["    }", "}"]);
        area.Write("L/Long.cs", Lines([.. lines]));
        area.Restore("Long.slnx");
    }

    private static string PocoUser(string ns, string cls)
        => Lines($"namespace {ns};", "", $"public static class {cls}", "{", "    public static Poco Make() => new Poco();", "}");

    public static void WriteExcl(SemanticWorkArea area)
    {
        area.Write("Excl.slnx", Slnx("Lib/Lib.csproj", "../Other/Other.csproj"));
        area.Write("Lib/Lib.csproj", Csproj(items: "<ItemGroup>"
            + "<Compile Include=\"..\\..\\Outside\\PocoOutside.cs\" Link=\"PocoOutside.cs\" />"
            + "<Compile Include=\"obj\\Generated\\PocoObj.cs\" />"
            + "<Compile Include=\"obj\\Generated\\CtxObj.cs\" />"
            + "</ItemGroup>"));
        area.Write("../Other/Other.csproj", Csproj(items: "<ItemGroup><ProjectReference Include=\"..\\Root\\Lib\\Lib.csproj\" /><Compile Include=\"obj\\Gen\\PocoOtherObj.cs\" /></ItemGroup>"));
        area.Write("Lib/Models.cs", Lines("namespace Fx.Excl;", "", "public class Poco", "{", "    public int Id { get; set; }", "    public string? Name { get; set; }", "}"));
        area.Write("Lib/Ctx.cs", Lines(
            "using System.Text.Json.Serialization;",
            "",
            "namespace Fx.Excl;",
            "",
            "[JsonSerializable(typeof(Poco))]",
            "public partial class Ctx : JsonSerializerContext",
            "{",
            "}"));
        area.Write("Lib/Ctx.Extra.cs", Lines("namespace Fx.Excl;", "", "public partial class Ctx", "{", "    public static int Marker => 1;", "}"));
        area.Write("Lib/Use.cs", PocoUser("Fx.Excl", "PocoUse"));
        area.Write("Lib/src/bin/Helper.cs", PocoUser("Fx.Excl", "BinHelper"));
        area.Write("Lib/obj/Generated/PocoObj.cs", PocoUser("Fx.Excl", "PocoObj"));
        area.Write("Lib/obj/Generated/CtxObj.cs", Lines("namespace Fx.Excl;", "", "public partial class Ctx", "{", "}"));
        area.Write("../Outside/PocoOutside.cs", PocoUser("Fx.Excl", "PocoOutside") + "\n" + Lines("public partial class Ctx", "{", "}"));
        area.Write("../Other/PocoOther.cs", Lines("namespace Fx.Other;", "", "public static class PocoOther", "{", "    public static Fx.Excl.Poco Make() => new Fx.Excl.Poco();", "}"));
        area.Write("../Other/obj/Gen/PocoOtherObj.cs", Lines("namespace Fx.Other;", "", "public static class PocoOtherObj", "{", "    public static Fx.Excl.Poco Make() => new Fx.Excl.Poco();", "}"));
        area.Restore("Excl.slnx");
    }

    public static void WriteDup(SemanticWorkArea area)
    {
        area.Write("Dup.slnx", Slnx("Lib/Lib.csproj", "C1/C1.csproj", "C2/C2.csproj"));
        area.Write("Lib/Lib.csproj", Csproj());
        area.Write("C1/C1.csproj", Csproj(items: "<ItemGroup><ProjectReference Include=\"..\\Lib\\Lib.csproj\" /><Compile Include=\"..\\Common\\Use.cs\" Link=\"Use.cs\" /></ItemGroup>"));
        area.Write("C2/C2.csproj", Csproj(items: "<ItemGroup><ProjectReference Include=\"..\\Lib\\Lib.csproj\" /><Compile Include=\"..\\common\\USE.cs\" Link=\"Use.cs\" /></ItemGroup>"));
        area.Write("Lib/Mark.cs", Lines(
            "namespace Fx.Dup;",
            "",
            "public static class Marker",
            "{",
            "    public static void Mark() { }",
            "",
            "    public static void Run() { Mark(); }",
            "}"));
        area.Write("Common/Use.cs", Lines("namespace Fx.DupUse;", "", "public static class UseMark", "{", "    public static void Go() { Fx.Dup.Marker.Mark(); }", "}"));
        area.Restore("Dup.slnx");
    }

    public static string LinkedUseSource(string cls, int value)
        => Lines("namespace Fx.Link;", "", $"public static class {cls}", "{", $"    public static int Call() => Api.Target({value});", "}");

    /// <summary>FX-Link: <c>Shared/Late.cs</c>는 처음에 쓰지 않는다.</summary>
    public static void WriteLink(SemanticWorkArea area)
    {
        area.Write("Link.slnx", Slnx("Lib/Lib.csproj"));
        area.Write("Lib/Lib.csproj", Csproj(items: "<ItemGroup><Compile Include=\"..\\Shared\\Existing.cs\" Link=\"Existing.cs\" /><Compile Include=\"..\\Shared\\Late.cs\" Link=\"Late.cs\" /></ItemGroup>"));
        area.Write("Lib/Api.cs", Lines("namespace Fx.Link;", "", "public static class Api", "{", "    public static int Target(int value) => value;", "}"));
        area.Write("Shared/Existing.cs", LinkedUseSource("Existing", 1));
        area.Restore("Link.slnx");
    }

    public static void WriteAt(SemanticWorkArea area)
    {
        area.Write("At.slnx", Slnx("Lib/Lib.csproj"));
        area.Write("Lib/Lib.csproj", Csproj());
        area.Write("Lib/Api.cs", Lines("namespace Fx.Lib;", "", "public static class Api", "{", "    public static int Target(int value) => value;", "}"));
        area.Write("Lib/At.cs", Lines(
            "namespace Fx.Lib;",
            "",
            "public static class At",
            "{",
            "    public static int Run()",
            "    {",
            "        int @class = 1;",
            "        return @class + 1;",
            "    }",
            "",
            "    public static int Mixed() => Nope.Target() + Api.Target(8);",
            "}"));
        area.Restore("At.slnx");
    }
}

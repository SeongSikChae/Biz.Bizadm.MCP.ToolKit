using System.Text.Json;

using Biz.Bizadm.MCP.ToolKit.CodeAnalysis;
using Biz.Bizadm.MCP.ToolKit.CodeSemantic;
using Biz.Bizadm.MCP.ToolKit.Tools.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeSemantic;

[TestClass]
public sealed class CodeSemanticRegistrationTests
{
    private static string MissingSolution => Path.Combine(Path.GetTempPath(), "x.slnx");

    private static CodeSemanticRoot Base(string name = "a") => new() { Name = name, SolutionPath = MissingSolution };

    private static ServiceCollection CreateServices(Action<CodeSemanticOptions> configure)
    {
        ServiceCollection services = new();
        services.AddMcpServer().WithCodeSemanticTools(configure);
        return services;
    }

    private static Dictionary<string, McpServerTool> CodeTools(ServiceCollection services)
    {
        using ServiceProvider provider = services.BuildServiceProvider();
        return provider.GetServices<McpServerTool>().Where(t => t.ProtocolTool.Name.StartsWith("code_", StringComparison.Ordinal))
            .ToDictionary(t => t.ProtocolTool.Name);
    }

    private static string[] Properties(McpServerTool tool)
        => tool.ProtocolTool.InputSchema.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();

    [TestMethod]
    public void WithCodeSemanticTools_RegistersThreeToolsWithSchemaAndHints()
    {
        Dictionary<string, McpServerTool> tools = CodeTools(CreateServices(o => o.Roots.Add(Base())));

        CollectionAssert.AreEqual(new[] { "code_find_references", "code_semantic_list_roots", "code_symbol_info" },
            tools.Keys.Order(StringComparer.Ordinal).ToArray());
        CollectionAssert.AreEqual(new[] { "column", "limit", "line", "name", "path", "root" }, Properties(tools["code_find_references"]));
        CollectionAssert.AreEqual(Array.Empty<string>(), Properties(tools["code_semantic_list_roots"]));
        CollectionAssert.AreEqual(new[] { "column", "line", "name", "path", "root" }, Properties(tools["code_symbol_info"]));

        foreach (McpServerTool tool in tools.Values)
        {
            Assert.IsFalse(tool.ProtocolTool.InputSchema.TryGetProperty("required", out _), tool.ProtocolTool.Name);
            ToolAnnotations hints = tool.ProtocolTool.Annotations!;
            Assert.IsTrue(hints.ReadOnlyHint, tool.ProtocolTool.Name);
            Assert.IsTrue(hints.IdempotentHint, tool.ProtocolTool.Name);
            Assert.IsFalse(hints.DestructiveHint, tool.ProtocolTool.Name);
            Assert.IsFalse(hints.OpenWorldHint, tool.ProtocolTool.Name);
        }
    }

    [TestMethod]
    public void BothRegistrations_KeepCodeAnalysisToolsUnchanged()
    {
        using SemanticWorkArea area = new();
        string analysisRoot = Path.Combine(area.Base, "analysis");
        Directory.CreateDirectory(analysisRoot);
        File.WriteAllText(Path.Combine(analysisRoot, "a.cs"), "class A { }");

        static void ConfigureAnalysis(CodeAnalysisOptions options, string folder)
            => options.Roots.Add(new CodeRoot { Name = "a", Path = folder });

        ServiceCollection onlyAnalysis = new();
        onlyAnalysis.AddMcpServer().WithCodeAnalysisTools(o => ConfigureAnalysis(o, analysisRoot));
        ServiceCollection both = new();
        both.AddMcpServer().WithCodeAnalysisTools(o => ConfigureAnalysis(o, analysisRoot)).WithCodeSemanticTools(o => o.Roots.Add(Base()));
        using ServiceProvider providerX = onlyAnalysis.BuildServiceProvider();
        using ServiceProvider providerY = both.BuildServiceProvider();
        Dictionary<string, McpServerTool> toolsX = providerX.GetServices<McpServerTool>().Where(t => t.ProtocolTool.Name.StartsWith("code_", StringComparison.Ordinal))
            .ToDictionary(t => t.ProtocolTool.Name);
        Dictionary<string, McpServerTool> toolsY = providerY.GetServices<McpServerTool>().Where(t => t.ProtocolTool.Name.StartsWith("code_", StringComparison.Ordinal))
            .ToDictionary(t => t.ProtocolTool.Name);

        CollectionAssert.AreEqual(
            new[] { "code_find_declarations", "code_find_references", "code_list_roots", "code_outline", "code_semantic_list_roots", "code_symbol_info" },
            toolsY.Keys.Order(StringComparer.Ordinal).ToArray());
        foreach (string name in new[] { "code_list_roots", "code_outline", "code_find_declarations" })
        {
            Assert.AreEqual(
                JsonSerializer.Serialize(toolsX[name].ProtocolTool, McpJsonUtilities.DefaultOptions),
                JsonSerializer.Serialize(toolsY[name].ProtocolTool, McpJsonUtilities.DefaultOptions),
                name);
        }

        CodeAnalysisTools analysisX = new(providerX.GetRequiredService<CodeAnalysisOptions>());
        CodeAnalysisTools analysisY = new(providerY.GetRequiredService<CodeAnalysisOptions>());
        Assert.AreEqual(analysisX.ListRoots(), analysisY.ListRoots());
        Assert.AreEqual(analysisX.Outline("a", "a.cs"), analysisY.Outline("a", "a.cs"));
        Assert.AreEqual(analysisX.FindDeclarations("a", "A"), analysisY.FindDeclarations("a", "A"));
    }

    [TestMethod]
    public void OnlySemanticRegistration_HasOnlySemanticTools()
    {
        Dictionary<string, McpServerTool> tools = CodeTools(CreateServices(o => o.Roots.Add(Base())));

        CollectionAssert.AreEqual(new[] { "code_find_references", "code_semantic_list_roots", "code_symbol_info" },
            tools.Keys.Order(StringComparer.Ordinal).ToArray());
        Assert.IsFalse(tools.ContainsKey("code_list_roots"));
        Assert.IsFalse(tools.ContainsKey("code_outline"));
        Assert.IsFalse(tools.ContainsKey("code_find_declarations"));
    }

    [TestMethod]
    [DataRow("Roots:null")]
    [DataRow("Roots:empty")]
    [DataRow("Roots:nullItem")]
    [DataRow("Name:null")]
    [DataRow("Name:empty")]
    [DataRow("Name:duplicate")]
    [DataRow("SolutionPath:null")]
    [DataRow("SolutionPath:empty")]
    [DataRow("SolutionPath:relative")]
    [DataRow("SolutionPath:txt")]
    [DataRow("SolutionPath:noExtension")]
    public void WithCodeSemanticTools_InvalidOptions_Throws(string change)
    {
        CodeSemanticRoot root = Base();
        List<CodeSemanticRoot?> roots = [root];
        switch (change)
        {
            case "Roots:null": roots = null!; break;
            case "Roots:empty": roots = []; break;
            case "Roots:nullItem": roots.Add(null); break;
            case "Name:null": root.Name = null!; break;
            case "Name:empty": root.Name = string.Empty; break;
            case "Name:duplicate": roots.Add(Base("A")); break;
            case "SolutionPath:null": root.SolutionPath = null!; break;
            case "SolutionPath:empty": root.SolutionPath = string.Empty; break;
            case "SolutionPath:relative": root.SolutionPath = "relative/x.slnx"; break;
            case "SolutionPath:txt": root.SolutionPath = Path.Combine(Path.GetTempPath(), "x.txt"); break;
            case "SolutionPath:noExtension": root.SolutionPath = Path.Combine(Path.GetTempPath(), "x"); break;
            default: Assert.Fail(change); break;
        }

        Assert.ThrowsExactly<ArgumentException>(() => CreateServices(o => o.Roots = roots!));
    }

    [TestMethod]
    public void WithCodeSemanticTools_NullArguments_Throw()
    {
        IMcpServerBuilder builder = new ServiceCollection().AddMcpServer();

        Assert.ThrowsExactly<ArgumentNullException>(() => builder.WithCodeSemanticTools(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => ((IMcpServerBuilder)null!).WithCodeSemanticTools(_ => { }));
    }

    [TestMethod]
    [DataRow(".sln")]
    [DataRow(".csproj")]
    [DataRow(".SLNX")]
    public void WithCodeSemanticTools_ValidOptions_DoNotThrow(string extension)
    {
        CodeSemanticRoot root = Base();
        root.SolutionPath = Path.Combine(Path.GetTempPath(), "x" + extension);

        using ServiceProvider provider = CreateServices(o => o.Roots.Add(root)).BuildServiceProvider();

        Assert.AreEqual(1, provider.GetRequiredService<CodeSemanticOptions>().Roots.Count);
    }

    [TestMethod]
    public void WithCodeSemanticTools_ReturnsSameBuilder()
    {
        IMcpServerBuilder builder = new ServiceCollection().AddMcpServer();

        Assert.AreSame(builder, builder.WithCodeSemanticTools(o => o.Roots.Add(Base())));
    }

    [TestMethod]
    public void WithCodeSemanticTools_RegisteredRootsAreNotAffectedByLaterChanges()
    {
        CodeSemanticRoot root = Base();
        root.Configuration = "Release";
        root.Description = "d";
        using ServiceProvider provider = CreateServices(o => o.Roots.Add(root)).BuildServiceProvider();

        root.Name = "changed";
        root.SolutionPath = Path.Combine(Path.GetTempPath(), "changed.slnx");
        root.Configuration = "Debug";
        CodeSemanticRoot registered = provider.GetRequiredService<CodeSemanticOptions>().Roots.Single();

        Assert.AreEqual("a", registered.Name);
        Assert.AreEqual(Path.GetFullPath(MissingSolution), registered.SolutionPath);
        Assert.AreEqual("Release", registered.Configuration);
        Assert.AreEqual("d", registered.Description);
    }

    [TestMethod]
    public void WithCodeSemanticTools_SolutionPathIsNormalized()
    {
        CodeSemanticRoot root = Base();
        root.SolutionPath = Path.Combine(Path.GetTempPath(), "sub", "..", "x.slnx");
        using ServiceProvider provider = CreateServices(o => o.Roots.Add(root)).BuildServiceProvider();

        Assert.AreEqual(Path.GetFullPath(MissingSolution), provider.GetRequiredService<CodeSemanticOptions>().Roots.Single().SolutionPath);
    }
}

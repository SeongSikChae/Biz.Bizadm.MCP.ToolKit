using Biz.Bizadm.MCP.ToolKit.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeAnalysis;

[TestClass]
public sealed class CodeAnalysisRegistrationTests
{
    private static ServiceCollection CreateServices(Action<CodeAnalysisOptions> configure)
    {
        ServiceCollection services = new();
        services.AddMcpServer().WithCodeAnalysisTools(configure);
        return services;
    }

    private static CodeRoot Base(string name = "a") => new() { Name = name, Path = Path.GetTempPath() };

    private static Dictionary<string, McpServerTool> RegisteredTools()
    {
        using ServiceProvider provider = CreateServices(o => o.Roots.Add(Base())).BuildServiceProvider();
        return provider.GetServices<McpServerTool>().Where(t => t.ProtocolTool.Name.StartsWith("code_", StringComparison.Ordinal))
            .ToDictionary(t => t.ProtocolTool.Name);
    }

    private static string[] Properties(McpServerTool tool)
        => tool.ProtocolTool.InputSchema.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();

    [TestMethod]
    public void WithCodeAnalysisTools_RegistersThreeToolsWithSchemaAndHints()
    {
        Dictionary<string, McpServerTool> tools = RegisteredTools();

        CollectionAssert.AreEqual(new[] { "code_find_declarations", "code_list_roots", "code_outline" },
            tools.Keys.Order(StringComparer.Ordinal).ToArray());
        CollectionAssert.AreEqual(new[] { "limit", "name", "path", "root" }, Properties(tools["code_find_declarations"]));
        CollectionAssert.AreEqual(Array.Empty<string>(), Properties(tools["code_list_roots"]));
        CollectionAssert.AreEqual(new[] { "path", "root" }, Properties(tools["code_outline"]));

        foreach (McpServerTool tool in tools.Values)
        {
            Assert.IsFalse(tool.ProtocolTool.InputSchema.TryGetProperty("required", out _), tool.ProtocolTool.Name);
            ModelContextProtocol.Protocol.ToolAnnotations hints = tool.ProtocolTool.Annotations!;
            Assert.IsTrue(hints.ReadOnlyHint, tool.ProtocolTool.Name);
            Assert.IsTrue(hints.IdempotentHint, tool.ProtocolTool.Name);
            Assert.IsFalse(hints.DestructiveHint, tool.ProtocolTool.Name);
            Assert.IsFalse(hints.OpenWorldHint, tool.ProtocolTool.Name);
        }
    }

    [TestMethod]
    [DataRow("Roots:null")]
    [DataRow("Roots:empty")]
    [DataRow("Roots:nullItem")]
    [DataRow("Name:null")]
    [DataRow("Name:empty")]
    [DataRow("Name:duplicate")]
    [DataRow("Path:null")]
    [DataRow("Path:empty")]
    [DataRow("Path:relative")]
    public void WithCodeAnalysisTools_InvalidRoots_Throws(string change)
    {
        CodeRoot root = Base();
        List<CodeRoot?> roots = [root];
        switch (change)
        {
            case "Roots:null": roots = null!; break;
            case "Roots:empty": roots = []; break;
            case "Roots:nullItem": roots.Add(null); break;
            case "Name:null": root.Name = null!; break;
            case "Name:empty": root.Name = string.Empty; break;
            case "Name:duplicate": roots.Add(Base("A")); break;
            case "Path:null": root.Path = null!; break;
            case "Path:empty": root.Path = string.Empty; break;
            case "Path:relative": root.Path = "relative/dir"; break;
            default: Assert.Fail(change); break;
        }

        Assert.ThrowsExactly<ArgumentException>(() => CreateServices(o => o.Roots = roots!));
    }

    [TestMethod]
    public void WithCodeAnalysisTools_NullArguments_Throw()
    {
        IMcpServerBuilder builder = new ServiceCollection().AddMcpServer();

        Assert.ThrowsExactly<ArgumentNullException>(() => builder.WithCodeAnalysisTools(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => ((IMcpServerBuilder)null!).WithCodeAnalysisTools(_ => { }));
    }

    [TestMethod]
    public void WithCodeAnalysisTools_ReturnsSameBuilder()
    {
        IMcpServerBuilder builder = new ServiceCollection().AddMcpServer();

        Assert.AreSame(builder, builder.WithCodeAnalysisTools(o => o.Roots.Add(Base())));
    }

    [TestMethod]
    public void WithCodeAnalysisTools_RegisteredRootsAreNotAffectedByLaterChanges()
    {
        CodeRoot root = Base();
        using ServiceProvider provider = CreateServices(o => o.Roots.Add(root)).BuildServiceProvider();

        root.Name = "changed";
        root.Path = Path.Combine(Path.GetTempPath(), "changed");
        CodeRoot registered = provider.GetRequiredService<CodeAnalysisOptions>().Roots.Single();

        Assert.AreEqual("a", registered.Name);
        Assert.AreEqual(Path.GetFullPath(Path.GetTempPath()), registered.Path);
    }

    [TestMethod]
    public void CodeOutline_Description_TellsToReadSmallFilesDirectly()
    {
        string description = RegisteredTools()["code_outline"].ProtocolTool.Description!;

        StringAssert.Contains(description, "작은 파일");
        StringAssert.Contains(description, "Read");
    }
}

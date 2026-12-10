using System.Text.Json;

using Biz.Bizadm.MCP.ToolKit.Ftp;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;

namespace Biz.Bizadm.MCP.ToolKit.Tests.Ftp;

[TestClass]
public sealed class FtpRegistrationTests
{
    private static ServiceCollection CreateServices(Action<FtpOptions> configure)
    {
        ServiceCollection services = new();
        services.AddMcpServer().WithFtpTools(configure);
        return services;
    }

    private static FtpInstance Base(string name = "a") => new()
    {
        Name = name,
        Host = "ftp.example.com",
        User = FtpTestSupport.User,
        Password = FtpTestSupport.Password,
    };

    private static Dictionary<string, McpServerTool> RegisteredTools()
    {
        using ServiceProvider provider = CreateServices(o => o.Instances.Add(Base())).BuildServiceProvider();
        return provider.GetServices<McpServerTool>().Where(t => t.ProtocolTool.Name.StartsWith("ftp_", StringComparison.Ordinal))
            .ToDictionary(t => t.ProtocolTool.Name);
    }

    private static string[] Properties(McpServerTool tool)
        => tool.ProtocolTool.InputSchema.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();

    [TestMethod]
    public void WithFtpTools_RegistersFourToolsWithSchema()
    {
        Dictionary<string, McpServerTool> tools = RegisteredTools();

        CollectionAssert.AreEqual(new[] { "ftp_download_file", "ftp_list_directory", "ftp_list_instances", "ftp_upload_file" },
            tools.Keys.Order(StringComparer.Ordinal).ToArray());
        CollectionAssert.AreEqual(new[] { "instance", "remotePath" }, Properties(tools["ftp_list_directory"]));
        CollectionAssert.AreEqual(new[] { "instance", "localPath", "overwrite", "remotePath" }, Properties(tools["ftp_download_file"]));
        CollectionAssert.AreEqual(new[] { "content", "contentBase64", "instance", "localPath", "overwrite", "remotePath" }, Properties(tools["ftp_upload_file"]));
    }

    [TestMethod]
    [DataRow("Name:null")]
    [DataRow("Name:empty")]
    [DataRow("Name:duplicate")]
    [DataRow("Host:null")]
    [DataRow("Host:empty")]
    [DataRow("Host:control")]
    [DataRow("Host:uri")]
    [DataRow("Port:0")]
    [DataRow("Port:65536")]
    [DataRow("User:null")]
    [DataRow("User:empty")]
    [DataRow("User:control")]
    [DataRow("Password:null")]
    [DataRow("Password:empty")]
    [DataRow("Password:control")]
    [DataRow("NameEncoding:undefined")]
    public void WithFtpTools_InvalidInstance_ThrowsWithoutPassword(string change)
    {
        FtpInstance instance = Base();
        List<FtpInstance> instances = [instance];
        switch (change)
        {
            case "Name:null": instance.Name = null!; break;
            case "Name:empty": instance.Name = string.Empty; break;
            case "Name:duplicate": instances.Add(Base("A")); break;
            case "Host:null": instance.Host = null!; break;
            case "Host:empty": instance.Host = string.Empty; break;
            case "Host:control": instance.Host = "ftp\u0001.x"; break;
            case "Host:uri": instance.Host = "ftp://x"; break;
            case "Port:0": instance.Port = 0; break;
            case "Port:65536": instance.Port = 65536; break;
            case "User:null": instance.User = null!; break;
            case "User:empty": instance.User = string.Empty; break;
            case "User:control": instance.User = "u\u0001"; break;
            case "Password:null": instance.Password = null!; break;
            case "Password:empty": instance.Password = string.Empty; break;
            case "Password:control": instance.Password = FtpTestSupport.Password + "\u0001"; break;
            case "NameEncoding:undefined": instance.NameEncoding = (FtpNameEncoding)99; break;
            default: Assert.Fail(change); break;
        }

        ArgumentException ex = Assert.ThrowsExactly<ArgumentException>(() => CreateServices(o =>
        {
            foreach (FtpInstance item in instances)
                o.Instances.Add(item);
        }));

        Assert.IsFalse(ex.Message.Contains(FtpTestSupport.Password, StringComparison.Ordinal), ex.Message);
    }

    [TestMethod]
    public void WithFtpTools_NoInstances_Throws()
    {
        ArgumentException ex = Assert.ThrowsExactly<ArgumentException>(() => CreateServices(_ => { }));

        Assert.IsFalse(ex.Message.Contains(FtpTestSupport.Password, StringComparison.Ordinal));
    }

    [TestMethod]
    public void WithFtpTools_NullArguments_Throw()
    {
        IMcpServerBuilder builder = new ServiceCollection().AddMcpServer();

        Assert.ThrowsExactly<ArgumentNullException>(() => builder.WithFtpTools(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => ((IMcpServerBuilder)null!).WithFtpTools(_ => { }));
    }

    [TestMethod]
    public void WithFtpTools_ReturnsSameBuilder()
    {
        IMcpServerBuilder builder = new ServiceCollection().AddMcpServer();

        Assert.AreSame(builder, builder.WithFtpTools(o => o.Instances.Add(Base())));
    }

    [TestMethod]
    public void WithFtpTools_RegisteredInstanceIsNotAffectedByLaterChanges()
    {
        FtpInstance instance = Base();
        using ServiceProvider provider = CreateServices(o => o.Instances.Add(instance)).BuildServiceProvider();

        instance.Host = "changed.example.com";
        instance.Name = "changed";
        FtpInstance registered = provider.GetRequiredService<FtpOptions>().Instances.Single();

        Assert.AreEqual("ftp.example.com", registered.Host);
        Assert.AreEqual("a", registered.Name);
    }

    [TestMethod]
    public void WithFtpTools_ToolAnnotationsMatchSpec()
    {
        Dictionary<string, McpServerTool> tools = RegisteredTools();

        // ReadOnlyHint, IdempotentHint, DestructiveHint, OpenWorldHint
        AssertHints(tools["ftp_list_instances"], true, true, false, false);
        AssertHints(tools["ftp_list_directory"], true, true, false, true);
        AssertHints(tools["ftp_download_file"], false, true, true, true);
        AssertHints(tools["ftp_upload_file"], false, false, true, true);
    }

    private static void AssertHints(McpServerTool tool, bool readOnly, bool idempotent, bool destructive, bool openWorld)
    {
        ModelContextProtocol.Protocol.ToolAnnotations hints = tool.ProtocolTool.Annotations!;
        string name = tool.ProtocolTool.Name;
        Assert.AreEqual(readOnly, hints.ReadOnlyHint, name);
        Assert.AreEqual(idempotent, hints.IdempotentHint, name);
        Assert.AreEqual(destructive, hints.DestructiveHint, name);
        Assert.AreEqual(openWorld, hints.OpenWorldHint, name);
    }
}

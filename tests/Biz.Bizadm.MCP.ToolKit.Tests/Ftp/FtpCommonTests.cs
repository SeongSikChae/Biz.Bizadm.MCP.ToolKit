using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

using Biz.Bizadm.MCP.ToolKit.Ftp;
using Biz.Bizadm.MCP.ToolKit.Tools.Ftp;
using FluentFTP;
using ModelContextProtocol;

namespace Biz.Bizadm.MCP.ToolKit.Tests.Ftp;

[TestClass]
public sealed class FtpCommonTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly string[] ToolKinds = ["list", "download", "upload"];

    public static IEnumerable<object?[]> MissingInstanceRows()
    {
        foreach (string tool in ToolKinds)
        {
            foreach (string? instance in new string?[] { null, "", "   ", "nope" })
                yield return [tool, instance];
        }
    }

    public static IEnumerable<object?[]> InputErrorRows()
    {
        const string format = "localPath must be an absolute local file path; UNC and device paths are not allowed.";
        const string remoteRequired = "remotePath is required.";
        const string exactlyOne = "Provide exactly one of content, contentBase64, or localPath.";
        foreach (string local in new[] { "relative.txt", @"\\server\share\a.txt", @"\\?\C:\a.txt" })
        {
            yield return ["download", "/a.txt", null, null, local, format];
            yield return ["upload", "/d/a.txt", null, null, local, format];
        }
        foreach (string? remote in new string?[] { null, "", "  " })
            yield return ["download", remote, null, null, "{tmp-file}", remoteRequired];
        foreach (string? remote in new string?[] { null, "" })
            yield return ["upload", remote, "x", null, null, remoteRequired];
        yield return ["upload", "/d/a.txt", null, null, null, exactlyOne];
        yield return ["upload", "/d/a.txt", "x", null, "{tmp-file}", exactlyOne];
        yield return ["upload", "/d/a.txt", "{big-content}", null, null, "content exceeds 5242880 bytes."];
        yield return ["upload", "/d/a.txt", null, "QQ", null, "contentBase64 is not valid base64."];
        yield return ["upload", "/d/a.txt", null, "{big-base64}", null, "contentBase64 exceeds 5242880 bytes."];
    }

    public static IEnumerable<object?[]> BlankPathRows()
    {
        yield return ["list", ""];
        yield return ["list", "  "];
        yield return ["download", ""];
        yield return ["download", "  "];
        yield return ["upload", ""];
    }

    public static IEnumerable<object?[]> RelativePathRows()
    {
        yield return ["/home/u", "list", "sub", "/home/u/sub"];
        yield return ["/home/u", "download", "sub/a.txt", "/home/u/sub/a.txt"];
        yield return ["/home/u", "upload", "sub/b.txt", "/home/u/sub/b.txt"];
        yield return ["/", "download", "a.txt", "/a.txt"];
    }

    public static IEnumerable<object?[]> UnencodableRows()
    {
        foreach (string tool in ToolKinds)
        {
            yield return [tool, "/폴더/a.txt"];
            yield return [tool, "폴더/a.txt"];
        }
    }

    public static IEnumerable<object?[]> FailureRows()
    {
        yield return ["rename-553"];
        yield return ["upload-451"];
        yield return ["connect-timeout"];
        yield return ["connect-socket"];
    }

    public static IEnumerable<object?[]> CaseRows()
    {
        yield return ["list", "/missing"];
        yield return ["download", "/missing/a.txt"];
        yield return ["upload", "/missing/a.txt"];
    }

    public static IEnumerable<object?[]> DotSegmentRows()
    {
        yield return ["list", "/home/u/..", "/home/u/.."];
        yield return ["list", "sub/../x", "/home/u/sub/../x"];
        yield return ["download", "../a.txt", "/home/u/../a.txt"];
        yield return ["upload", "/home/u/a..b.txt", "/home/u/a..b.txt"];
        yield return ["upload", "../up.txt", "/home/u/../up.txt"];
    }

    public static IEnumerable<object?[]> CleanedPathRows()
    {
        yield return ["list", " /d/ ", "/d"];
        yield return ["list", "sub//", "/home/u/sub"];
        yield return ["download", @"\d\a.txt", "/d/a.txt"];
        yield return ["download", "/d//a.txt ", "/d/a.txt"];
        yield return ["upload", @" sub\b.txt", "/home/u/sub/b.txt"];
    }

    public static IEnumerable<object?[]> RejectedCharacterRows()
    {
        yield return ["list", "/d/100%", false, "FTP 'test' list /d/100% failed: "];
        yield return ["download", "/d/a;b.txt", false, "FTP 'test' download /d/a;b.txt failed: "];
        yield return ["download", "/d/a;b.txt", true, "FTP 'test' download /d/a;b.txt failed: "];
        yield return ["upload", "/d/50%.txt", false, "FTP 'test' upload /d/50%.txt failed: "];
    }

    private static FakeFtpSessionFactory FakeWith(params string[] directories)
    {
        FakeFtpSessionFactory fake = new();
        foreach (string directory in directories)
            fake.Directories.Add(directory);
        return fake;
    }

    [TestMethod]
    public async Task EachCall_ConnectsAndDisposesOnce()
    {
        FakeFtpSessionFactory fake = FakeWith();
        FtpTools tools = FtpTestSupport.Tools(fake);

        await tools.ListDirectory("test", "/", TestContext.CancellationToken);
        await tools.ListDirectory("test", "/", TestContext.CancellationToken);

        Assert.AreEqual(2, fake.ConnectCount);
        CollectionAssert.AreEqual(new[] { true, true }, fake.AllPreviousDisposedAtConnect);
        Assert.IsTrue(fake.Sessions.All(s => s.Disposed));
    }

    [TestMethod]
    public void ListInstances_DoesNotConnect()
    {
        FakeFtpSessionFactory fake = FakeWith();

        _ = FtpTestSupport.Tools(fake).ListInstances();

        Assert.AreEqual(0, fake.ConnectCount);
    }

    [TestMethod]
    [DynamicData(nameof(MissingInstanceRows))]
    public async Task MissingOrUnknownInstance_FailsWithNamesWithoutConnect(string tool, string? instance)
    {
        FakeFtpSessionFactory fake = FakeWith();
        FtpTools tools = FtpTestSupport.Tools(fake, null, FtpTestSupport.Instance("prod"), FtpTestSupport.Instance("dev"));

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(
            () => FtpTestSupport.CallAsync(tools, tool, instance, "/a.txt", TestContext.CancellationToken, content: tool == "upload" ? "x" : null));

        string expected = instance == "nope" ? "Unknown FTP instance 'nope'. Registered instances: " : "instance is required. Registered instances: ";
        StringAssert.StartsWith(ex.Message, expected);
        StringAssert.Contains(ex.Message, "prod");
        StringAssert.Contains(ex.Message, "dev");
        Assert.AreEqual(0, fake.ConnectCount);
    }

    [TestMethod]
    [DynamicData(nameof(InputErrorRows))]
    public async Task InputErrors_FailWithoutServerOrLocalAccess(string tool, string? remotePath, string? content, string? contentBase64, string? localPath, string expected)
    {
        using TempFolder tmp = new();
        FakeFtpSessionFactory fake = FakeWith("/d");
        FtpTools tools = FtpTestSupport.Tools(fake);

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(() => FtpTestSupport.CallAsync(tools, tool, "test", remotePath, TestContext.CancellationToken,
            Expand(content), Expand(contentBase64), localPath == "{tmp-file}" ? tmp.File("a.txt") : localPath));

        Assert.AreEqual(expected, ex.Message);
        Assert.AreEqual(0, fake.ConnectCount);
        Assert.IsEmpty(Directory.GetFileSystemEntries(tmp.Path));
    }

    private static string? Expand(string? value) => value switch
    {
        "{big-content}" => new string('a', 5 * 1024 * 1024 + 1),
        "{big-base64}" => Convert.ToBase64String(new byte[5 * 1024 * 1024 + 1]),
        _ => value,
    };

    [TestMethod]
    [DynamicData(nameof(BlankPathRows))]
    public async Task BlankPathInputs_SameAsOmitted(string tool, string blank)
    {
        async Task<string> Run(string? value)
        {
            FakeFtpSessionFactory fake = FakeWith("/d", "/home/u");
            fake.WorkingDirectory = "/home/u";
            fake.Files["/a.txt"] = Encoding.UTF8.GetBytes("abc");
            fake.ListItems = [new FtpListItem { Name = "x.txt", FullName = "/home/u/x.txt", Type = FtpObjectType.File, Size = 1 }];
            FtpTools tools = FtpTestSupport.Tools(fake);
            return tool switch
            {
                "list" => await tools.ListDirectory("test", value, TestContext.CancellationToken),
                "download" => await tools.DownloadFile("test", "/a.txt", value, null, TestContext.CancellationToken),
                _ => await tools.UploadFile("test", "/d/u.txt", "x", null, value, null, TestContext.CancellationToken),
            };
        }

        string blankResult = await Run(blank);
        string omittedResult = await Run(null);

        Assert.AreEqual(omittedResult, blankResult);
        if (tool == "download")
            Assert.AreEqual("""{"text":"abc"}""", blankResult);
    }

    [TestMethod]
    [DynamicData(nameof(RelativePathRows))]
    public async Task RelativeRemotePath_ResolvedAgainstWorkingDirectory(string workingDirectory, string tool, string remotePath, string expected)
    {
        FakeFtpSessionFactory fake = FakeWith("/", workingDirectory, "/home/u/sub");
        fake.WorkingDirectory = workingDirectory;
        fake.Files["/home/u/sub/a.txt"] = [1];
        fake.Files["/a.txt"] = [1];
        fake.ListItems = [new FtpListItem { Name = "a.txt", FullName = "/home/u/sub/a.txt", Type = FtpObjectType.File, Size = 1 }];
        FtpTools tools = FtpTestSupport.Tools(fake);

        string result = await FtpTestSupport.CallWithDefaultsAsync(tools, tool, remotePath, TestContext.CancellationToken);

        switch (tool)
        {
            case "list":
                CollectionAssert.AreEqual(new[] { expected }, fake.ListedPaths);
                StringAssert.Contains(result, "\"path\":\"/home/u/sub/a.txt\"");
                break;
            case "download":
                CollectionAssert.AreEqual(new[] { expected }, fake.DownloadedPaths);
                break;
            default:
                Assert.AreEqual(expected, fake.Renames.Single().To);
                Assert.IsTrue(Regex.IsMatch(fake.UploadedPaths.Single(), "^" + Regex.Escape(expected) + @"\.[0-9a-f]{32}\.tmp$"), fake.UploadedPaths.Single());
                break;
        }
    }

    [TestMethod]
    [DynamicData(nameof(UnencodableRows))]
    public async Task UnencodableRemotePath_FailsBeforePathCommand(string tool, string remotePath)
    {
        FakeFtpSessionFactory fake = FakeWith("/home/u");
        fake.WorkingDirectory = "/home/u";
        fake.Encoding = Encoding.ASCII;
        FtpTools tools = FtpTestSupport.Tools(fake);

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(() => FtpTestSupport.CallWithDefaultsAsync(tools, tool, remotePath, TestContext.CancellationToken));

        Assert.AreEqual("remotePath cannot be encoded in ASCII.", ex.Message);
        Assert.AreEqual(0, fake.PathCallCount);
    }

    [TestMethod]
    public async Task UnencodableRemotePath_AsciiPathPassesAsciiSession()
    {
        FakeFtpSessionFactory fake = new() { Encoding = Encoding.ASCII };
        fake.Files["/a.txt"] = Encoding.ASCII.GetBytes("abc");

        string result = await FtpTestSupport.Tools(fake).DownloadFile("test", "/a.txt", null, null, TestContext.CancellationToken);

        Assert.AreEqual("""{"text":"abc"}""", result);
    }

    [TestMethod]
    [DataRow("utf8", "UTF-8")]
    [DataRow("cp949", "CP949")]
    public async Task UnencodableRemotePath_NamesTheSessionEncoding(string encoding, string name)
    {
        FakeFtpSessionFactory fake = new()
        {
            Encoding = encoding == "utf8" ? new UTF8Encoding(false) : CodePagesEncodingProvider.Instance.GetEncoding(949)!,
        };
        string unencodable = encoding == "utf8" ? "/a\ud800.txt" : "/a\u0e01.txt";

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(() => FtpTestSupport.Tools(fake).DownloadFile("test", unencodable, null, null, TestContext.CancellationToken));

        Assert.AreEqual($"remotePath cannot be encoded in {name}.", ex.Message);
        Assert.AreEqual(0, fake.PathCallCount);
    }

    [TestMethod]
    public async Task Cp949Call_ThenGlobalEncodingStillFails()
    {
        TcpListener listener = new(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        FtpInstance instance = FtpTestSupport.Instance();
        instance.Host = "127.0.0.1";
        instance.Port = port;
        instance.NameEncoding = FtpNameEncoding.Cp949;
        FtpTools tools = new(new FtpOptions { Instances = [instance] }, new FluentFtpSessionFactory());

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(() => tools.ListDirectory("test", "/", TestContext.CancellationToken));

        StringAssert.StartsWith(ex.Message, "FTP 'test' list / failed: ");
        Assert.ThrowsExactly<NotSupportedException>(() => Encoding.GetEncoding(949));
    }

    [TestMethod]
    [DynamicData(nameof(FailureRows))]
    public async Task ServerReplyAndTransportFailures_UseCommonFormat(string failure)
    {
        FakeFtpSessionFactory fake = FakeWith("/d");
        fake.Files["/d/a.txt"] = [1];
        SocketException socket = new((int)SocketError.ConnectionRefused);
        string tool = failure.StartsWith("connect", StringComparison.Ordinal) ? "list" : "upload";
        string path = tool == "list" ? "/d" : "/d/a.txt";
        switch (failure)
        {
            case "rename-553": fake.RenameFailure = new FtpReplyException("553", "file exists"); break;
            case "upload-451": fake.UploadFailure = new FtpReplyException("451", "local error"); break;
            case "connect-timeout": fake.ConnectFailure = new TimeoutException("Timed out trying to connect!"); break;
            default: fake.ConnectFailure = socket; break;
        }
        FtpTools tools = FtpTestSupport.Tools(fake);

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(
            () => FtpTestSupport.CallAsync(tools, tool, "test", path, TestContext.CancellationToken, content: tool == "upload" ? "x" : null, overwrite: true));

        string expected = failure switch
        {
            "rename-553" => "FTP 'test' upload /d/a.txt failed: 553 file exists",
            "upload-451" => "FTP 'test' upload /d/a.txt failed: 451 local error",
            "connect-timeout" => "FTP 'test' list /d failed: Timed out trying to connect!",
            _ => $"FTP 'test' list /d failed: {socket.Message}",
        };
        StringAssert.StartsWith(ex.Message, expected);
    }

    [TestMethod]
    public async Task Failures_NeverContainPassword()
    {
        List<string> messages = [];
        foreach (Exception failure in new Exception[] { new FtpReplyException("530", "Login incorrect."), new TimeoutException("Timed out") })
        {
            foreach (string tool in ToolKinds)
            {
                FakeFtpSessionFactory fake = FakeWith("/d");
                fake.ConnectFailure = failure;
                messages.Add((await Assert.ThrowsExactlyAsync<McpException>(
                    () => FtpTestSupport.CallWithDefaultsAsync(FtpTestSupport.Tools(fake), tool, "/d/a.txt", TestContext.CancellationToken))).Message);
            }
        }

        TcpListener listener = new(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        FtpInstance real = FtpTestSupport.Instance();
        real.Host = "127.0.0.1";
        real.Port = port;
        FtpTools closed = new(new FtpOptions { Instances = [real] }, new FluentFtpSessionFactory());
        messages.Add((await Assert.ThrowsExactlyAsync<McpException>(() => closed.ListDirectory("test", "/", TestContext.CancellationToken))).Message);

        FakeFtpSessionFactory ok = FakeWith("/d");
        ok.Files["/d/a.txt"] = Encoding.UTF8.GetBytes("abc");
        ok.ListItems = [new FtpListItem { Name = "a.txt", FullName = "/d/a.txt", Type = FtpObjectType.File, Size = 3 }];
        FtpTools tools = FtpTestSupport.Tools(ok);
        messages.Add(tools.ListInstances());
        messages.Add(await tools.ListDirectory("test", "/d", TestContext.CancellationToken));
        messages.Add(await tools.DownloadFile("test", "/d/a.txt", null, null, TestContext.CancellationToken));
        messages.Add(await tools.UploadFile("test", "/d/b.txt", "x", null, null, null, TestContext.CancellationToken));

        Assert.HasCount(11, messages);
        foreach (string message in messages)
        {
            Assert.IsFalse(message.Contains(FtpTestSupport.Password, StringComparison.Ordinal), message);
            Assert.IsFalse(message.Contains(FtpTestSupport.User, StringComparison.Ordinal), message);
        }
    }

    [TestMethod]
    [DynamicData(nameof(CaseRows))]
    public async Task InstanceCaseDiffers_ErrorUsesRegisteredName(string tool, string remotePath)
    {
        FakeFtpSessionFactory fake = FakeWith();
        FtpTools tools = FtpTestSupport.Tools(fake, null, FtpTestSupport.Instance("Prod"));

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(
            () => FtpTestSupport.CallAsync(tools, tool, "prod", remotePath, TestContext.CancellationToken, content: tool == "upload" ? "x" : null));

        StringAssert.StartsWith(ex.Message, "FTP 'Prod' ");
    }

    [TestMethod]
    [DynamicData(nameof(DotSegmentRows))]
    public async Task DotSegments_SentUnresolved(string tool, string remotePath, string expected)
    {
        FakeFtpSessionFactory fake = FakeWith("/home/u", "/home/u/..");
        fake.WorkingDirectory = "/home/u";
        fake.Directories.Add("/home/u/sub/../x");
        fake.Files["/home/u/../a.txt"] = [1];
        FtpTools tools = FtpTestSupport.Tools(fake);

        await FtpTestSupport.CallWithDefaultsAsync(tools, tool, remotePath, TestContext.CancellationToken);

        string received = tool switch
        {
            "list" => fake.ListedPaths.Single(),
            "download" => fake.DownloadedPaths.Single(),
            _ => fake.Renames.Single().To,
        };
        Assert.AreEqual(expected, received);
    }

    [TestMethod]
    [DynamicData(nameof(CleanedPathRows))]
    public async Task RemotePath_IsCleanedBeforeSending(string tool, string remotePath, string expected)
    {
        FakeFtpSessionFactory fake = FakeWith("/d", "/home/u", "/home/u/sub");
        fake.WorkingDirectory = "/home/u";
        fake.Files["/d/a.txt"] = [1];
        FtpTools tools = FtpTestSupport.Tools(fake);

        await FtpTestSupport.CallWithDefaultsAsync(tools, tool, remotePath, TestContext.CancellationToken);

        string received = tool switch
        {
            "list" => fake.ListedPaths.Single(),
            "download" => fake.DownloadedPaths.Single(),
            _ => fake.Renames.Single().To,
        };
        Assert.AreEqual(expected, received);
    }

    [TestMethod]
    [DataRow("/", "/")]
    [DataRow("//", "/")]
    [DataRow(" / ", "/")]
    [DataRow("/a/sub / /", "/a/sub")]
    [DataRow(@"\a\\b\", "/a/b")]
    [DataRow("  a/b/  ", "a/b")]
    [DataRow("a /b", "a /b")]
    [DataRow("/a/./b/../c..d", "/a/./b/../c..d")]
    public void CleanPath_AppliesRules(string input, string expected)
        => Assert.AreEqual(expected, FtpTools.CleanPath(input));

    [TestMethod]
    [DynamicData(nameof(RejectedCharacterRows))]
    public async Task RejectedCharacter_FailsWithoutPathCommand(string tool, string remotePath, bool withLocalPath, string expectedStart)
    {
        using TempFolder tmp = new();
        FakeFtpSessionFactory fake = FakeWith("/d");
        fake.Files["/d/a;b.txt"] = [1];
        FtpTools tools = FtpTestSupport.Tools(fake);

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(() => FtpTestSupport.CallAsync(tools, tool, "test", remotePath, TestContext.CancellationToken,
            content: tool == "upload" ? "x" : null, localPath: withLocalPath ? tmp.File("a.txt") : null, overwrite: tool == "upload" ? true : null));

        StringAssert.StartsWith(ex.Message, expectedStart);
        Assert.AreEqual(0, fake.PathCallCount);
        Assert.IsEmpty(Directory.GetFileSystemEntries(tmp.Path));
    }

    [TestMethod]
    [DataRow("/d/a\u0001b")]
    [DataRow("/d/a\u007Fb")]
    [DataRow("/d/a|b")]
    [DataRow("/d/a\u202Eb")]
    [DataRow("/d/a\u2066b")]
    public async Task RejectedCharacter_OtherMembersOfTheSet(string remotePath)
    {
        FakeFtpSessionFactory fake = FakeWith("/d");

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(() => FtpTestSupport.Tools(fake).ListDirectory("test", remotePath, TestContext.CancellationToken));

        StringAssert.EndsWith(ex.Message, "remotePath contains a character that is not allowed.");
        Assert.AreEqual(0, fake.PathCallCount);
    }
}

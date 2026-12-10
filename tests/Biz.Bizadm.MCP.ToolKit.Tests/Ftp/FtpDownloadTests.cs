using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using Biz.Bizadm.MCP.ToolKit.Ftp;
using Biz.Bizadm.MCP.ToolKit.Tools.Ftp;
using ModelContextProtocol;

namespace Biz.Bizadm.MCP.ToolKit.Tests.Ftp;

[TestClass]
public sealed class FtpDownloadTests
{
    private const int Limit = 5 * 1024 * 1024;

    public TestContext TestContext { get; set; } = null!;

    private static byte[] Hex(string hex) => Convert.FromHexString(hex);

    private static string[] TempFiles(string folder) => [.. Directory.GetFiles(folder, "~ftp-*.tmp").Select(Path.GetFileName)!];

    [TestMethod]
    public async Task Download_KeepsBytes()
    {
        using TempFolder tmp = new();
        byte[] original = Hex("0D0A00410A0DFF");
        FakeFtpSessionFactory fake = new();
        fake.Files["/r.bin"] = original;
        FtpTools tools = FtpTestSupport.Tools(fake);

        JsonNode inline = JsonNode.Parse(await tools.DownloadFile("test", "/r.bin", null, null, TestContext.CancellationToken))!;
        JsonNode saved = JsonNode.Parse(await tools.DownloadFile("test", "/r.bin", tmp.File("r.bin"), null, TestContext.CancellationToken))!;

        CollectionAssert.AreEqual(original, Convert.FromBase64String((string)inline["contentBase64"]!));
        CollectionAssert.AreEqual(original, File.ReadAllBytes(tmp.File("r.bin")));
        Assert.AreEqual(tmp.File("r.bin"), (string?)saved["savedPath"]);
    }

    [TestMethod]
    [DataRow("a.txt", "EFBBBF41", true, false)]
    [DataRow("b.txt", "410042", true, false)]
    [DataRow("c.bin", "EAB080", true, false)]
    [DataRow("d.txt", "C328", false, false)]
    [DataRow("e.txt", "*5242880x61", true, false)]
    [DataRow("c.bin", "EAB080", true, true)]
    public async Task Download_InlineTextOrBase64(string name, string hex, bool expectText, bool cp949)
    {
        byte[] original = hex.StartsWith('*') ? Enumerable.Repeat((byte)0x61, Limit).ToArray() : Hex(hex);
        FakeFtpSessionFactory fake = new();
        fake.Files["/" + name] = original;
        FtpInstance instance = FtpTestSupport.Instance();
        if (cp949)
        {
            instance.NameEncoding = FtpNameEncoding.Cp949;
            fake.Encoding = CodePagesEncodingProvider.Instance.GetEncoding(949)!;
        }
        FtpTools tools = FtpTestSupport.Tools(fake, null, instance);

        JsonNode result = JsonNode.Parse(await tools.DownloadFile("test", "/" + name, null, null, TestContext.CancellationToken))!;

        if (expectText)
        {
            CollectionAssert.AreEqual(original, new UTF8Encoding(false).GetBytes((string)result["text"]!));
            Assert.IsFalse(result.AsObject().ContainsKey("contentBase64"));
        }
        else
        {
            CollectionAssert.AreEqual(original, Convert.FromBase64String((string)result["contentBase64"]!));
            Assert.IsFalse(result.AsObject().ContainsKey("text"));
        }
        Assert.IsFalse(result.AsObject().ContainsKey("savedPath"));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Download_OverLimitWithoutLocalPath_Fails(bool wrapped)
    {
        FakeFtpSessionFactory fake = new() { WrapStreamExceptions = wrapped };
        fake.Files["/big.bin"] = new byte[Limit + 1];

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(() => FtpTestSupport.Tools(fake).DownloadFile("test", "/big.bin", null, null, TestContext.CancellationToken));

        Assert.AreEqual("FTP 'test' download /big.bin failed: file is larger than 5242880 bytes. Provide localPath to save on the MCP server host.", ex.Message);
    }

    [TestMethod]
    public async Task Download_ToLocalPath_SavesAndReturnsSavedPath()
    {
        using TempFolder tmp = new();
        Directory.CreateDirectory(tmp.File("x"));
        FakeFtpSessionFactory fake = new();
        byte[] big = new byte[6 * 1024 * 1024];
        new Random(1).NextBytes(big);
        fake.Files["/s.txt"] = Encoding.UTF8.GetBytes("hello");
        fake.Files["/big.bin"] = big;
        FtpTools tools = FtpTestSupport.Tools(fake);
        string indirect = Path.Combine(tmp.Path, "x", "..", "t.txt");

        JsonNode first = JsonNode.Parse(await tools.DownloadFile("test", "/s.txt", tmp.File("s.txt"), null, TestContext.CancellationToken))!;
        JsonNode second = JsonNode.Parse(await tools.DownloadFile("test", "/s.txt", indirect, null, TestContext.CancellationToken))!;
        JsonNode third = JsonNode.Parse(await tools.DownloadFile("test", "/big.bin", tmp.File("big.bin"), null, TestContext.CancellationToken))!;

        CollectionAssert.AreEqual(fake.Files["/s.txt"], File.ReadAllBytes(tmp.File("s.txt")));
        CollectionAssert.AreEqual(fake.Files["/s.txt"], File.ReadAllBytes(tmp.File("t.txt")));
        CollectionAssert.AreEqual(big, File.ReadAllBytes(tmp.File("big.bin")));
        Assert.AreEqual(tmp.File("s.txt"), (string?)first["savedPath"]);
        Assert.AreEqual(tmp.File("t.txt"), (string?)second["savedPath"]);
        Assert.AreEqual(Path.GetFullPath(indirect), (string?)second["savedPath"]);
        Assert.AreEqual(tmp.File("big.bin"), (string?)third["savedPath"]);
        Assert.IsFalse(((string?)third["savedPath"])!.Contains("~ftp-", StringComparison.Ordinal));
        Assert.IsFalse(third.AsObject().ContainsKey("text"));
        Assert.IsFalse(third.AsObject().ContainsKey("contentBase64"));
        Assert.IsEmpty(TempFiles(tmp.Path));
    }

    [TestMethod]
    public async Task Download_ToLocalPath_SmallFileAlsoReturnsText()
    {
        using TempFolder tmp = new();
        FakeFtpSessionFactory fake = new();
        fake.Files["/s.txt"] = Encoding.UTF8.GetBytes("hello");

        JsonNode result = JsonNode.Parse(await FtpTestSupport.Tools(fake).DownloadFile("test", "/s.txt", tmp.File("s.txt"), null, TestContext.CancellationToken))!;

        Assert.AreEqual("hello", (string?)result["text"]);
        Assert.AreEqual(tmp.File("s.txt"), (string?)result["savedPath"]);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow(false)]
    public async Task Download_ExistingLocalFileWithoutOverwrite_FailsBeforeConnect(bool? overwrite)
    {
        using TempFolder tmp = new();
        string local = tmp.File("a.txt");
        await File.WriteAllTextAsync(local, "old", TestContext.CancellationToken);
        DateTime stamp = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(local, stamp);
        FakeFtpSessionFactory fake = new();
        fake.Files["/a.txt"] = Encoding.UTF8.GetBytes("new");

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(() => FtpTestSupport.Tools(fake).DownloadFile("test", "/a.txt", local, overwrite, TestContext.CancellationToken));

        Assert.AreEqual("localPath already exists. Set overwrite=true to replace it.", ex.Message);
        Assert.AreEqual(0, fake.ConnectCount);
        Assert.AreEqual("old", await File.ReadAllTextAsync(local, TestContext.CancellationToken));
        Assert.AreEqual(stamp, File.GetLastWriteTimeUtc(local));
    }

    [TestMethod]
    public async Task Download_Overwrite_ReplacesLocalFile()
    {
        using TempFolder tmp = new();
        string local = tmp.File("a.txt");
        await File.WriteAllTextAsync(local, "old", TestContext.CancellationToken);
        FakeFtpSessionFactory fake = new();
        fake.Files["/a.txt"] = Encoding.UTF8.GetBytes("new-content");

        await FtpTestSupport.Tools(fake).DownloadFile("test", "/a.txt", local, true, TestContext.CancellationToken);

        Assert.AreEqual("new-content", await File.ReadAllTextAsync(local, TestContext.CancellationToken));
        Assert.IsEmpty(TempFiles(tmp.Path));
    }

    [TestMethod]
    public async Task Download_MissingParent_FailsBeforeConnect()
    {
        using TempFolder tmp = new();
        FakeFtpSessionFactory fake = new();
        fake.Files["/a.txt"] = [1];

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(
            () => FtpTestSupport.Tools(fake).DownloadFile("test", "/a.txt", tmp.File(Path.Combine("nodir", "a.txt")), null, TestContext.CancellationToken));

        StringAssert.StartsWith(ex.Message, "localPath could not be written: ");
        Assert.AreEqual(0, fake.ConnectCount);
        Assert.IsFalse(Directory.Exists(tmp.File("nodir")));
    }

    [TestMethod]
    public async Task Download_ParentIsAFile_FailsBeforeConnect()
    {
        using TempFolder tmp = new();
        await File.WriteAllTextAsync(tmp.File("file"), "x", TestContext.CancellationToken);
        FakeFtpSessionFactory fake = new();

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(
            () => FtpTestSupport.Tools(fake).DownloadFile("test", "/a.txt", tmp.File(Path.Combine("file", "a.txt")), null, TestContext.CancellationToken));

        StringAssert.StartsWith(ex.Message, "localPath could not be written: ");
        Assert.AreEqual(0, fake.ConnectCount);
    }

    [TestMethod]
    public async Task Download_TempFileNamingAndCleanup()
    {
        using TempFolder tmp = new();
        List<string[]> seen = [];
        FakeFtpSessionFactory fake = new() { BeforeDownload = _ => seen.Add(TempFiles(tmp.Path)) };
        fake.Files["/a.txt"] = Encoding.UTF8.GetBytes("abc");
        FtpTools tools = FtpTestSupport.Tools(fake);

        await tools.DownloadFile("test", "/a.txt", tmp.File("a.txt"), null, TestContext.CancellationToken);
        await tools.DownloadFile("test", "/a.txt", tmp.File("a.txt"), true, TestContext.CancellationToken);

        Assert.HasCount(2, seen);
        foreach (string[] names in seen)
        {
            Assert.HasCount(1, names);
            Assert.IsTrue(Regex.IsMatch(names[0], "^~ftp-[0-9a-f]{32}\\.tmp$"), names[0]);
        }
        Assert.AreNotEqual(seen[0][0], seen[1][0]);
        Assert.IsEmpty(TempFiles(tmp.Path));
        Assert.AreEqual("abc", await File.ReadAllTextAsync(tmp.File("a.txt"), TestContext.CancellationToken));
    }

    [TestMethod]
    [DataRow("transfer-fails-over-existing")]
    [DataRow("target-readonly")]
    [DataRow("transfer-fails-no-existing")]
    public async Task Download_Failure_KeepsLocalFile(string scenario)
    {
        using TempFolder tmp = new();
        string local = tmp.File("a.txt");
        bool existing = scenario != "transfer-fails-no-existing";
        if (existing)
            await File.WriteAllTextAsync(local, "old", TestContext.CancellationToken);
        if (scenario == "target-readonly")
            File.SetAttributes(local, FileAttributes.ReadOnly);
        FakeFtpSessionFactory fake = new();
        fake.Files["/a.txt"] = Encoding.UTF8.GetBytes("new");
        if (scenario != "target-readonly")
        {
            fake.DownloadOverride = (_, stream) =>
            {
                stream.Write([1, 2, 3, 4]);
                throw new FtpReplyException("426", "transfer aborted");
            };
        }

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(() => FtpTestSupport.Tools(fake).DownloadFile("test", "/a.txt", local, true, TestContext.CancellationToken));

        if (scenario == "target-readonly")
            StringAssert.StartsWith(ex.Message, "localPath could not be written: ");
        else
            Assert.AreEqual("FTP 'test' download /a.txt failed: 426 transfer aborted", ex.Message);
        if (existing)
            Assert.AreEqual("old", await File.ReadAllTextAsync(local, TestContext.CancellationToken));
        else
            Assert.IsFalse(File.Exists(local));
        Assert.IsEmpty(TempFiles(tmp.Path));
    }

    [TestMethod]
    public async Task Download_Failure_AppendsDeleteError()
    {
        using TempFolder tmp = new();
        FakeFtpSessionFactory fake = new()
        {
            DownloadOverride = (_, stream) =>
            {
                stream.Write([1, 2, 3, 4]);
                foreach (string temp in Directory.GetFiles(tmp.Path, "~ftp-*.tmp"))
                    File.SetAttributes(temp, FileAttributes.ReadOnly);
                throw new FtpReplyException("426", "transfer aborted");
            },
        };
        FtpTools tools = FtpTestSupport.Tools(fake, FtpTestSupport.FixedGuid(1));

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(() => tools.DownloadFile("test", "/a.txt", tmp.File("a.txt"), null, TestContext.CancellationToken));

        StringAssert.StartsWith(ex.Message,
            $"FTP 'test' download /a.txt failed: 426 transfer aborted; temporary file {tmp.File("~ftp-00000000000000000000000000000001.tmp")} could not be deleted: ");
    }

    [TestMethod]
    public async Task Download_RemoteFileMissing_FailsWithReplyAndLeavesNothing()
    {
        using TempFolder tmp = new();
        FakeFtpSessionFactory fake = new();

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(
            () => FtpTestSupport.Tools(fake).DownloadFile("test", "/none.txt", tmp.File("none.txt"), null, TestContext.CancellationToken));

        Assert.AreEqual("FTP 'test' download /none.txt failed: 550 File not found", ex.Message);
        Assert.IsEmpty(Directory.GetFileSystemEntries(tmp.Path));
    }

    [TestMethod]
    public async Task Download_FileAppearsDuringTransfer_FailsWithoutChangingIt()
    {
        using TempFolder tmp = new();
        string local = tmp.File("a.txt");
        FakeFtpSessionFactory fake = new() { BeforeDownload = _ => File.WriteAllText(local, "intruder") };
        fake.Files["/a.txt"] = Encoding.UTF8.GetBytes("new");

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(() => FtpTestSupport.Tools(fake).DownloadFile("test", "/a.txt", local, null, TestContext.CancellationToken));

        Assert.AreEqual("localPath already exists. Set overwrite=true to replace it.", ex.Message);
        Assert.AreEqual("intruder", await File.ReadAllTextAsync(local, TestContext.CancellationToken));
        Assert.IsEmpty(TempFiles(tmp.Path));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow(true)]
    public async Task Download_LocalPathIsDirectory_FailsBeforeConnect(bool? overwrite)
    {
        using TempFolder tmp = new();
        Directory.CreateDirectory(tmp.File("dir"));
        FakeFtpSessionFactory fake = new();
        fake.Files["/a.txt"] = [1];

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(() => FtpTestSupport.Tools(fake).DownloadFile("test", "/a.txt", tmp.File("dir"), overwrite, TestContext.CancellationToken));

        Assert.AreEqual("localPath is a directory.", ex.Message);
        Assert.AreEqual(0, fake.ConnectCount);
    }
}

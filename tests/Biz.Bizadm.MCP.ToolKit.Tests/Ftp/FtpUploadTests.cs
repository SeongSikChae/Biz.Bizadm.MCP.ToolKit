using System.Text;
using System.Text.RegularExpressions;

using Biz.Bizadm.MCP.ToolKit.Ftp;
using Biz.Bizadm.MCP.ToolKit.Tools.Ftp;
using ModelContextProtocol;

namespace Biz.Bizadm.MCP.ToolKit.Tests.Ftp;

[TestClass]
public sealed class FtpUploadTests
{
    public TestContext TestContext { get; set; } = null!;

    private static FakeFtpSessionFactory FakeWithFolder(string folder = "/d")
    {
        FakeFtpSessionFactory fake = new();
        fake.Directories.Add(folder);
        return fake;
    }

    [TestMethod]
    public async Task Upload_KeepsBytes()
    {
        FakeFtpSessionFactory fake = FakeWithFolder();
        byte[] original = Convert.FromHexString("0D0A00410A0DFF");

        await FtpTestSupport.Tools(fake).UploadFile("test", "/d/k.bin", null, Convert.ToBase64String(original), null, null, TestContext.CancellationToken);

        CollectionAssert.AreEqual(original, fake.Files["/d/k.bin"]);
    }

    [TestMethod]
    public async Task Upload_EachSource_UploadsBytes()
    {
        using TempFolder tmp = new();
        await File.WriteAllBytesAsync(tmp.File("src.bin"), [1, 2, 3, 4], TestContext.CancellationToken);
        FakeFtpSessionFactory fake = FakeWithFolder();
        FtpTools tools = FtpTestSupport.Tools(fake);

        await tools.UploadFile("test", "/d/c1", "한글\r\n", null, null, null, TestContext.CancellationToken);
        await tools.UploadFile("test", "/d/c2", null, "AAEC", null, null, TestContext.CancellationToken);
        await tools.UploadFile("test", "/d/c3", null, null, tmp.File("src.bin"), null, TestContext.CancellationToken);

        CollectionAssert.AreEqual(Convert.FromHexString("ED959CEAB8800D0A"), fake.Files["/d/c1"]);
        CollectionAssert.AreEqual(new byte[] { 0, 1, 2 }, fake.Files["/d/c2"]);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4 }, fake.Files["/d/c3"]);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow(false)]
    public async Task Upload_ExistingWithoutOverwrite_Fails(bool? overwrite)
    {
        FakeFtpSessionFactory fake = FakeWithFolder();
        fake.Files["/d/a.txt"] = Encoding.UTF8.GetBytes("old");

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(
            () => FtpTestSupport.Tools(fake).UploadFile("test", "/d/a.txt", "new", null, null, overwrite, TestContext.CancellationToken));

        Assert.AreEqual("FTP 'test' upload /d/a.txt failed: remote file already exists. Set overwrite=true to replace it.", ex.Message);
        Assert.AreEqual("old", Encoding.UTF8.GetString(fake.Files["/d/a.txt"]));
        Assert.IsEmpty(fake.UploadedPaths);
    }

    [TestMethod]
    public async Task Upload_ExistingWithOverwrite_ReplacesViaRename()
    {
        FakeFtpSessionFactory fake = FakeWithFolder();
        fake.Files["/d/a.txt"] = Encoding.UTF8.GetBytes("old");

        await FtpTestSupport.Tools(fake).UploadFile("test", "/d/a.txt", "new", null, null, true, TestContext.CancellationToken);

        Assert.AreEqual("new", Encoding.UTF8.GetString(fake.Files["/d/a.txt"]));
        Assert.DoesNotContain("/d/a.txt", fake.DeletedPaths);
    }

    [TestMethod]
    public async Task Upload_MissingParent_Fails()
    {
        FakeFtpSessionFactory fake = new();
        string[] directories = [.. fake.Directories];

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(
            () => FtpTestSupport.Tools(fake).UploadFile("test", "/nodir/a.txt", "x", null, null, null, TestContext.CancellationToken));

        Assert.AreEqual("FTP 'test' upload /nodir/a.txt failed: remote directory does not exist.", ex.Message);
        Assert.IsEmpty(fake.Files);
        CollectionAssert.AreEquivalent(directories, fake.Directories.ToArray());
        Assert.IsEmpty(fake.UploadedPaths);
    }

    [TestMethod]
    public async Task Upload_FailureAfterParentDisappears_ReportsMissingDirectoryWithoutDeleteAttempt()
    {
        FakeFtpSessionFactory fake = FakeWithFolder();
        fake.BeforeUpload = _ => fake.Directories.Remove("/d");
        fake.UploadFailure = new FtpReplyException("550", "No such directory");
        fake.DeleteFailure = new FtpReplyException("550", "permission denied");

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(
            () => FtpTestSupport.Tools(fake).UploadFile("test", "/d/a.txt", "x", null, null, null, TestContext.CancellationToken));

        Assert.AreEqual("FTP 'test' upload /d/a.txt failed: remote directory does not exist.", ex.Message);
        Assert.IsEmpty(fake.DeletedPaths);
    }

    [TestMethod]
    public async Task Upload_EmptyLocalFile_UploadsZeroBytes()
    {
        using TempFolder tmp = new();
        await File.WriteAllBytesAsync(tmp.File("empty.bin"), [], TestContext.CancellationToken);
        FakeFtpSessionFactory fake = FakeWithFolder();

        string result = await FtpTestSupport.Tools(fake).UploadFile("test", "/d/e.bin", null, null, tmp.File("empty.bin"), null, TestContext.CancellationToken);

        Assert.IsEmpty(fake.Files["/d/e.bin"]);
        Assert.AreEqual("""{"remotePath":"/d/e.bin","size":0}""", result);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, true)]
    public async Task Upload_UsesTempNameInSameFolder(bool remoteExists, bool overwrite)
    {
        FakeFtpSessionFactory fake = FakeWithFolder();
        if (remoteExists)
            fake.Files["/d/a.txt"] = Encoding.UTF8.GetBytes("old");
        FtpTools tools = FtpTestSupport.Tools(fake);

        await tools.UploadFile("test", "/d/a.txt", "x", null, null, overwrite, TestContext.CancellationToken);
        await tools.UploadFile("test", "/d/a.txt", "x", null, null, true, TestContext.CancellationToken);

        Assert.HasCount(2, fake.UploadedPaths);
        foreach (string name in fake.UploadedPaths)
            Assert.IsTrue(Regex.IsMatch(name, @"^/d/a\.txt\.[0-9a-f]{32}\.tmp$"), name);
        Assert.AreNotEqual(fake.UploadedPaths[0], fake.UploadedPaths[1]);
        Assert.IsFalse(fake.Files.Keys.Any(k => k.EndsWith(".tmp", StringComparison.Ordinal)));
        Assert.AreEqual("x", Encoding.UTF8.GetString(fake.Files["/d/a.txt"]));
    }

    [TestMethod]
    [DataRow("upload")]
    [DataRow("rename")]
    public async Task Upload_UploadOrRenameFailure_KeepsRemoteFile(string failingStep)
    {
        FakeFtpSessionFactory fake = FakeWithFolder();
        fake.Files["/d/a.txt"] = Encoding.UTF8.GetBytes("old");
        Configure(fake, failingStep);

        await Assert.ThrowsExactlyAsync<McpException>(
            () => FtpTestSupport.Tools(fake).UploadFile("test", "/d/a.txt", "new", null, null, true, TestContext.CancellationToken));

        Assert.AreEqual("old", Encoding.UTF8.GetString(fake.Files["/d/a.txt"]));
    }

    [TestMethod]
    [DataRow("upload", false)]
    [DataRow("rename", false)]
    [DataRow("upload", true)]
    [DataRow("rename", true)]
    public async Task Upload_Failure_DeletesTempOrAppendsDeleteError(string failingStep, bool deleteFails)
    {
        FakeFtpSessionFactory fake = FakeWithFolder();
        fake.Files["/d/a.txt"] = Encoding.UTF8.GetBytes("old");
        Configure(fake, failingStep);
        if (deleteFails)
            fake.DeleteFailure = new FtpReplyException("550", "permission denied");
        const string temp = "/d/a.txt.00000000000000000000000000000001.tmp";
        string baseMessage = failingStep == "upload"
            ? "FTP 'test' upload /d/a.txt failed: 451 disk full"
            : "FTP 'test' upload /d/a.txt failed: 553 file exists";

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(
            () => FtpTestSupport.Tools(fake, FtpTestSupport.FixedGuid(1)).UploadFile("test", "/d/a.txt", "new", null, null, true, TestContext.CancellationToken));

        if (deleteFails)
        {
            Assert.AreEqual($"{baseMessage}; temporary file {temp} could not be deleted: 550 permission denied", ex.Message);
        }
        else
        {
            Assert.AreEqual(baseMessage, ex.Message);
            Assert.IsFalse(fake.Files.ContainsKey(temp));
        }
        CollectionAssert.AreEqual(new[] { temp }, fake.DeletedPaths);
    }

    private static void Configure(FakeFtpSessionFactory fake, string failingStep)
    {
        if (failingStep == "upload")
        {
            fake.PartialUploadBytes = Encoding.UTF8.GetBytes("ne");
            fake.UploadFailure = new FtpReplyException("451", "disk full");
        }
        else
        {
            fake.RenameFailure = new FtpReplyException("553", "file exists");
        }
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("b64")]
    public async Task Upload_EmptyContent_UploadsZeroBytes(string kind)
    {
        FakeFtpSessionFactory fake = FakeWithFolder();
        FtpTools tools = FtpTestSupport.Tools(fake);

        if (kind == "")
            await tools.UploadFile("test", "/d/e.txt", "", null, null, null, TestContext.CancellationToken);
        else
            await tools.UploadFile("test", "/d/e.txt", null, "", null, null, TestContext.CancellationToken);

        Assert.IsEmpty(fake.Files["/d/e.txt"]);
    }

    [TestMethod]
    [DataRow("/d/a.txt", "abc", null, false, """{"remotePath":"/d/a.txt","size":3}""")]
    [DataRow("/d/b.txt", null, "AAEC", false, """{"remotePath":"/d/b.txt","size":3}""")]
    [DataRow("/d/c.bin", null, null, true, """{"remotePath":"/d/c.bin","size":4}""")]
    [DataRow("/d/e.txt", "", null, false, """{"remotePath":"/d/e.txt","size":0}""")]
    [DataRow("sub/r.txt", "가", null, false, """{"remotePath":"/home/u/sub/r.txt","size":3}""")]
    [DataRow("sub/../s.txt", "x", null, false, """{"remotePath":"/home/u/sub/../s.txt","size":1}""")]
    public async Task Upload_ReturnsFullPathAndSize(string remotePath, string? content, string? contentBase64, bool fromLocal, string expected)
    {
        using TempFolder tmp = new();
        await File.WriteAllBytesAsync(tmp.File("four.bin"), [1, 2, 3, 4], TestContext.CancellationToken);
        FakeFtpSessionFactory fake = FakeWithFolder();
        fake.WorkingDirectory = "/home/u";
        fake.Directories.Add("/home/u");
        fake.Directories.Add("/home/u/sub");
        fake.Directories.Add("/home/u/sub/..");

        string result = await FtpTestSupport.Tools(fake).UploadFile("test", remotePath, content, contentBase64, fromLocal ? tmp.File("four.bin") : null, null, TestContext.CancellationToken);

        Assert.AreEqual(expected, result);
    }

    [TestMethod]
    public async Task Upload_MissingLocalFile_FailsBeforeConnect()
    {
        using TempFolder tmp = new();
        FakeFtpSessionFactory fake = FakeWithFolder();
        string missing = tmp.File("none.bin");

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(
            () => FtpTestSupport.Tools(fake).UploadFile("test", "/d/a.bin", null, null, missing, null, TestContext.CancellationToken));

        Assert.AreEqual($"localPath was not found: {missing}", ex.Message);
        Assert.AreEqual(0, fake.ConnectCount);
    }

    [TestMethod]
    public async Task Upload_LockedLocalFile_FailsWithReadErrorAfterConnect()
    {
        using TempFolder tmp = new();
        string locked = tmp.File("locked.bin");
        await File.WriteAllBytesAsync(locked, [1], TestContext.CancellationToken);
        FakeFtpSessionFactory fake = FakeWithFolder();
        using FileStream holder = new(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(
            () => FtpTestSupport.Tools(fake).UploadFile("test", "/d/a.bin", null, null, locked, null, TestContext.CancellationToken));

        StringAssert.StartsWith(ex.Message, "localPath could not be read: ");
        Assert.AreEqual(1, fake.ConnectCount);
        Assert.IsEmpty(fake.UploadedPaths);
    }
}

using System.Text.Json.Nodes;

using Biz.Bizadm.MCP.ToolKit.Tools.Ftp;
using FluentFTP;
using ModelContextProtocol;

namespace Biz.Bizadm.MCP.ToolKit.Tests.Ftp;

[TestClass]
public sealed class FtpListDirectoryTests
{
    public TestContext TestContext { get; set; } = null!;

    private static FtpListItem Item(string name, string fullName, FtpObjectType type = FtpObjectType.File, long size = 0, DateTime? modified = null)
        => new() { Name = name, FullName = fullName, Type = type, Size = size, Modified = modified ?? DateTime.MinValue };

    [TestMethod]
    public async Task ListDirectory_MapsServerItemsInOrder()
    {
        FakeFtpSessionFactory fake = new();
        fake.Directories.Add("/d");
        fake.ListItems =
        [
            Item(".", "/d/."),
            Item("c.txt", "/d/c.txt", FtpObjectType.File, 3),
            Item("..", "/d/.."),
            Item("B", "/d/B", FtpObjectType.Directory, -1),
            Item("a.txt", "/d/a.txt", FtpObjectType.Link, 7),
        ];

        JsonArray items = JsonNode.Parse(await FtpTestSupport.Tools(fake).ListDirectory("test", "/d", TestContext.CancellationToken))!.AsArray();

        Assert.HasCount(3, items);
        CollectionAssert.AreEqual(new[] { "c.txt", "B", "a.txt" }, items.Select(i => (string)i!["name"]!).ToArray());
        CollectionAssert.AreEqual(new[] { "/d/c.txt", "/d/B", "/d/a.txt" }, items.Select(i => (string)i!["path"]!).ToArray());
        CollectionAssert.AreEqual(new[] { "file", "directory", "link" }, items.Select(i => (string)i!["type"]!).ToArray());
        Assert.AreEqual(3L, (long?)items[0]!["size"]);
        Assert.IsNull(items[1]!["size"]);
        Assert.AreEqual(7L, (long?)items[2]!["size"]);
        CollectionAssert.AreEqual(new[] { "/d" }, fake.ListedPaths);
    }

    [TestMethod]
    public async Task ListDirectory_RemotePathOmitted_ListsWorkingDirectory()
    {
        FakeFtpSessionFactory fake = new() { WorkingDirectory = "/home/u" };
        fake.Directories.Add("/home/u");
        fake.ListItems = [Item("x.txt", "/home/u/x.txt")];

        JsonArray items = JsonNode.Parse(await FtpTestSupport.Tools(fake).ListDirectory("test", null, TestContext.CancellationToken))!.AsArray();

        CollectionAssert.AreEqual(new[] { "/home/u" }, fake.ListedPaths);
        Assert.AreEqual("x.txt", (string?)items.Single()!["name"]);
    }

    [TestMethod]
    public async Task ListDirectory_Modified()
    {
        FakeFtpSessionFactory fake = new();
        fake.Directories.Add("/d");
        fake.ListItems =
        [
            Item("x", "/d/x", modified: new DateTime(2026, 1, 1, 10, 30, 0, DateTimeKind.Unspecified)),
            Item("y", "/d/y", modified: DateTime.MinValue),
        ];

        JsonArray items = JsonNode.Parse(await FtpTestSupport.Tools(fake).ListDirectory("test", "/d", TestContext.CancellationToken))!.AsArray();

        Assert.AreEqual("2026-01-01T10:30:00", (string?)items[0]!["modified"]);
        Assert.IsNull(items[1]!["modified"]);
    }

    [TestMethod]
    public async Task ListDirectory_Size()
    {
        FakeFtpSessionFactory fake = new();
        fake.Directories.Add("/d");
        fake.ListItems = [Item("s", "/d/s", size: 5), Item("n", "/d/n", size: -1)];

        JsonArray items = JsonNode.Parse(await FtpTestSupport.Tools(fake).ListDirectory("test", "/d", TestContext.CancellationToken))!.AsArray();

        Assert.AreEqual(5L, (long?)items[0]!["size"]);
        Assert.IsNull(items[1]!["size"]);
    }

    [TestMethod]
    [DataRow("/missing")]
    [DataRow("/file.txt")]
    public async Task ListDirectory_MissingOrFilePath_FailsWithReply(string remotePath)
    {
        FakeFtpSessionFactory fake = new();
        fake.Files["/file.txt"] = [1];

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(() => FtpTestSupport.Tools(fake).ListDirectory("test", remotePath, TestContext.CancellationToken));

        Assert.AreEqual($"FTP 'test' list {remotePath} failed: 550 No such directory", ex.Message);
        Assert.IsEmpty(fake.ListedPaths);
    }

    [TestMethod]
    public async Task ListDirectory_RemotePathOmittedAndMissingWorkingDirectory_UsesShortFormat()
    {
        FakeFtpSessionFactory fake = new() { WorkingDirectory = "/gone" };

        McpException ex = await Assert.ThrowsExactlyAsync<McpException>(() => FtpTestSupport.Tools(fake).ListDirectory("test", null, TestContext.CancellationToken));

        Assert.AreEqual("FTP 'test' list failed: 550 No such directory", ex.Message);
    }
}

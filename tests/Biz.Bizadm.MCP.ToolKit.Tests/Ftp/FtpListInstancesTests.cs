using System.Text.Json.Nodes;

using Biz.Bizadm.MCP.ToolKit.Ftp;
using Biz.Bizadm.MCP.ToolKit.Tools.Ftp;

namespace Biz.Bizadm.MCP.ToolKit.Tests.Ftp;

[TestClass]
public sealed class FtpListInstancesTests
{
    [TestMethod]
    public void ListInstances_ReturnsFieldsWithoutCredentials()
    {
        FtpInstance prod = FtpTestSupport.Instance("prod");
        prod.Port = 2121;
        prod.NameEncoding = FtpNameEncoding.Cp949;
        prod.Description = "운영";
        FtpInstance dev = FtpTestSupport.Instance("dev");
        dev.Host = "10.0.0.5";
        FtpTools tools = FtpTestSupport.Tools(new FakeFtpSessionFactory(), instances: [prod, dev]);

        string json = tools.ListInstances();

        JsonArray items = JsonNode.Parse(json)!.AsArray();
        Assert.HasCount(2, items);
        Dictionary<string, JsonNode> byName = items.ToDictionary(i => (string)i!["name"]!, i => i!);
        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse("""{"name":"prod","description":"운영","host":"ftp.example.com","port":2121,"nameEncoding":"Cp949"}"""), byName["prod"]));
        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse("""{"name":"dev","description":null,"host":"10.0.0.5","port":21,"nameEncoding":"Auto"}"""), byName["dev"]));
        Assert.IsFalse(json.Contains(FtpTestSupport.User, StringComparison.Ordinal));
        Assert.IsFalse(json.Contains(FtpTestSupport.Password, StringComparison.Ordinal));
    }
}

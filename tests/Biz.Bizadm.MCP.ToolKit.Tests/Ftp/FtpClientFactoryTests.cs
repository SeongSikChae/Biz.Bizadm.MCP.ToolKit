using System.Text;

using Biz.Bizadm.MCP.ToolKit.Ftp;
using FluentFTP;
using FluentFTP.Exceptions;

namespace Biz.Bizadm.MCP.ToolKit.Tests.Ftp;

[TestClass]
public sealed class FtpClientFactoryTests
{
    [TestMethod]
    public void CreateClient_PortOmitted_Uses21()
    {
        using AsyncFtpClient client = FluentFtpSessionFactory.CreateClient(FtpTestSupport.Instance());

        Assert.AreEqual(21, client.Port);
    }

    [TestMethod]
    public void CreateClient_PortGiven_UsesIt()
    {
        FtpInstance instance = FtpTestSupport.Instance();
        instance.Port = 2121;

        using AsyncFtpClient client = FluentFtpSessionFactory.CreateClient(instance);

        Assert.AreEqual(2121, client.Port);
    }

    [TestMethod]
    public void CreateClient_UsesPassiveOnly()
    {
        using AsyncFtpClient client = FluentFtpSessionFactory.CreateClient(FtpTestSupport.Instance());

        Assert.AreEqual(FtpDataConnectionType.AutoPassive, client.Config.DataConnectionType);
    }

    [TestMethod]
    [DataRow(FtpNameEncoding.Cp949, 949)]
    [DataRow(FtpNameEncoding.Utf8, 65001)]
    [DataRow(null, 20127)]
    public void CreateClient_NameEncoding_SetsClientEncoding(FtpNameEncoding? nameEncoding, int codePage)
    {
        FtpInstance instance = FtpTestSupport.Instance();
        instance.NameEncoding = nameEncoding;

        using AsyncFtpClient client = FluentFtpSessionFactory.CreateClient(instance);

        Assert.AreEqual(codePage, client.Encoding.CodePage);
    }

    [TestMethod]
    public void CreateClient_Cp949_DoesNotRegisterGlobalProvider()
    {
        FtpInstance instance = FtpTestSupport.Instance();
        instance.NameEncoding = FtpNameEncoding.Cp949;

        using AsyncFtpClient client = FluentFtpSessionFactory.CreateClient(instance);

        Assert.ThrowsExactly<NotSupportedException>(() => Encoding.GetEncoding(949));
    }

    [TestMethod]
    public void CreateClient_SanitizeSettings()
    {
        using AsyncFtpClient client = FluentFtpSessionFactory.CreateClient(FtpTestSupport.Instance());
        FtpConfig defaults = new();

        Assert.IsFalse(client.Config.SanitizeTraversal);
        Assert.AreEqual(defaults.SanitizeMode, client.Config.SanitizeMode);
        Assert.AreEqual(defaults.SanitizeUrlEncoding, client.Config.SanitizeUrlEncoding);
        Assert.AreEqual(defaults.SanitizeControlChars, client.Config.SanitizeControlChars);
        Assert.AreEqual(defaults.SanitizeUnicodeSpoofing, client.Config.SanitizeUnicodeSpoofing);
        Assert.AreEqual(defaults.SanitizeMultiline, client.Config.SanitizeMultiline);
    }

    [TestMethod]
    public void Translate_CommandException_UsesCodeAndReplyText()
    {
        Exception wrapped = new FtpException("failed", new FtpCommandException("550", "No such file"));

        FtpReplyException reply = (FtpReplyException)FluentFtpSession.Translate(wrapped);

        Assert.AreEqual("550", reply.Code);
        Assert.AreEqual("No such file", reply.ReplyMessage);
    }

    [TestMethod]
    public void Translate_OtherException_IsReturnedUnchanged()
    {
        TimeoutException timeout = new("Timed out");

        Assert.AreSame(timeout, FluentFtpSession.Translate(timeout));
    }
}

using Biz.Bizadm.MCP.ToolKit.Ftp;
using Biz.Bizadm.MCP.ToolKit.Relay;
using Biz.Bizadm.MCP.ToolKit.Tools.Ftp;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>FTP Tool을 MCP Server에 등록하는 확장 메서드</summary>
public static class FtpMcpServerBuilderExtensions
{
    internal const string Label = "FTP";

    /// <summary>평문 FTP Tool(ftp_list_instances, ftp_list_directory, ftp_download_file, ftp_upload_file)을 인스턴스 옵션과 함께 등록한다.</summary>
    /// <param name="builder">Tool을 등록할 MCP Server 빌더</param>
    /// <param name="configure">FTP 인스턴스 옵션 설정</param>
    /// <returns>같은 <paramref name="builder"/></returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> 또는 <paramref name="configure"/>가 null이다.</exception>
    /// <exception cref="ArgumentException">인스턴스가 없거나, Name이 비었거나 중복(대소문자 무시)이거나, Host가 비었거나 제어 문자가 있거나 호스트 이름이 아니거나, Port가 1~65535 밖이거나, User·Password가 비었거나 제어 문자가 있거나, NameEncoding이 정의되지 않은 값이다. 메시지에 Password 값은 넣지 않는다.</exception>
    public static IMcpServerBuilder WithFtpTools(this IMcpServerBuilder builder, Action<FtpOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        FtpOptions options = new();
        configure(options);
        FtpOptions validated = Validate(options);

        builder.Services.AddSingleton(validated);
        builder.Services.AddSingleton<IFtpSessionFactory, FluentFtpSessionFactory>();
        builder.WithTools<FtpTools>();
        return builder;
    }

    private static FtpOptions Validate(FtpOptions options)
    {
        McpRelayValidation.RequireInstances(Label, options.Instances);

        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        List<FtpInstance> copies = [];
        foreach (FtpInstance instance in options.Instances)
        {
            if (string.IsNullOrEmpty(instance.Name))
                throw new ArgumentException("FTP instance Name is required", nameof(options));
            string name = instance.Name;
            if (!names.Add(name))
                throw new ArgumentException($"Duplicate FTP instance name: {name}", nameof(options));

            RequireText(name, "Host", instance.Host);
            if (Uri.CheckHostName(instance.Host) == UriHostNameType.Unknown)
                throw new ArgumentException($"FTP instance '{name}' Host must be a host name or an IP address", nameof(options));
            if (instance.Port is < 1 or > 65535)
                throw new ArgumentException($"FTP instance '{name}' Port must be between 1 and 65535", nameof(options));
            RequireText(name, "User", instance.User);
            RequireText(name, "Password", instance.Password);
            if (instance.NameEncoding is { } encoding && !Enum.IsDefined(encoding))
                throw new ArgumentException($"FTP instance '{name}' NameEncoding must be Utf8 or Cp949", nameof(options));

            copies.Add(new FtpInstance
            {
                Name = name,
                Host = instance.Host,
                Port = instance.Port,
                User = instance.User,
                Password = instance.Password,
                NameEncoding = instance.NameEncoding,
                Description = instance.Description,
            });
        }

        return new FtpOptions { Instances = copies.AsReadOnly() };
    }

    // 값은 메시지에 넣지 않는다
    private static void RequireText(string name, string property, string? value)
    {
        if (string.IsNullOrEmpty(value))
            throw new ArgumentException($"FTP instance '{name}' {property} is required", "options");
        if (value.Any(char.IsControl))
            throw new ArgumentException($"FTP instance '{name}' {property} must not contain control characters", "options");
    }
}

using Biz.Bizadm.MCP.ToolKit.CodeAnalysis;
using Biz.Bizadm.MCP.ToolKit.Relay;
using Biz.Bizadm.MCP.ToolKit.Tools.CodeAnalysis;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>코드 분석 Tool을 MCP Server에 등록하는 확장 메서드</summary>
public static class CodeAnalysisMcpServerBuilderExtensions
{
    internal const string Label = "code root";

    /// <summary>코드 분석 Tool(code_list_roots, code_outline, code_find_declarations)을 루트 옵션과 함께 등록한다.</summary>
    /// <param name="builder">Tool을 등록할 MCP Server 빌더</param>
    /// <param name="configure">코드 분석 루트 옵션 설정</param>
    /// <returns>같은 <paramref name="builder"/></returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> 또는 <paramref name="configure"/>가 null이다.</exception>
    /// <exception cref="ArgumentException">루트 목록이 null이거나 비었거나 null 항목이 있거나, Name이 비었거나 중복(대소문자 무시)이거나, Path가 비었거나 완전한 절대 경로가 아니다.</exception>
    public static IMcpServerBuilder WithCodeAnalysisTools(this IMcpServerBuilder builder, Action<CodeAnalysisOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        CodeAnalysisOptions options = new();
        configure(options);
        CodeAnalysisOptions validated = Validate(options);

        builder.Services.AddSingleton(validated);
        builder.WithTools<CodeAnalysisTools>();
        return builder;
    }

    private static CodeAnalysisOptions Validate(CodeAnalysisOptions options)
    {
        McpRelayValidation.RequireInstances(Label, options.Roots);

        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        List<CodeRoot> copies = [];
        foreach (CodeRoot item in options.Roots)
        {
            CodeRoot root = McpRelayValidation.NotNull(Label, item);
            if (string.IsNullOrEmpty(root.Name))
                throw new ArgumentException("Code root Name is required", nameof(options));
            if (!names.Add(root.Name))
                throw new ArgumentException($"Duplicate code root name: {root.Name}", nameof(options));
            if (string.IsNullOrEmpty(root.Path))
                throw new ArgumentException($"Code root '{root.Name}' Path is required", nameof(options));
            if (!Path.IsPathFullyQualified(root.Path))
                throw new ArgumentException($"Code root '{root.Name}' Path must be a fully qualified absolute path", nameof(options));

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(root.Path);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                throw new ArgumentException($"Code root '{root.Name}' Path is not a valid path", nameof(options), ex);
            }

            copies.Add(new CodeRoot { Name = root.Name, Path = fullPath, Description = root.Description });
        }

        return new CodeAnalysisOptions { Roots = copies.AsReadOnly() };
    }
}

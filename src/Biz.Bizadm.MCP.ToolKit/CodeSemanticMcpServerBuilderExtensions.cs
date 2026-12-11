using Biz.Bizadm.MCP.ToolKit.CodeSemantic;
using Biz.Bizadm.MCP.ToolKit.Relay;
using Biz.Bizadm.MCP.ToolKit.Tools.CodeSemantic;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>의미 분석 Tool을 MCP Server에 등록하는 확장 메서드</summary>
public static class CodeSemanticMcpServerBuilderExtensions
{
    internal const string Label = "code semantic root";

    private static readonly string[] SolutionExtensions = [".sln", ".slnx", ".csproj"];

    /// <summary>의미 분석 Tool(code_find_references, code_symbol_info, code_semantic_list_roots)을 루트 옵션과 함께 등록한다. 열어 둔 작업 공간은 서비스 공급자를 닫을 때 함께 닫는다.</summary>
    /// <param name="builder">Tool을 등록할 MCP Server 빌더</param>
    /// <param name="configure">의미 분석 루트 옵션 설정</param>
    /// <returns>같은 <paramref name="builder"/></returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> 또는 <paramref name="configure"/>가 null이다.</exception>
    /// <exception cref="ArgumentException">루트 목록이 null이거나 비었거나 null 항목이 있거나, Name이 비었거나 중복(대소문자 무시)이거나, SolutionPath가 비었거나 완전한 절대 경로가 아니거나 확장자가 .sln·.slnx·.csproj가 아니다.</exception>
    public static IMcpServerBuilder WithCodeSemanticTools(this IMcpServerBuilder builder, Action<CodeSemanticOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        CodeSemanticOptions options = new();
        configure(options);
        CodeSemanticOptions validated = Validate(options);

        builder.Services.AddSingleton(validated);
        builder.Services.AddSingleton(sp => new CodeWorkspaceCache(sp.GetRequiredService<CodeSemanticOptions>()));
        builder.WithTools<CodeSemanticTools>();
        return builder;
    }

    private static CodeSemanticOptions Validate(CodeSemanticOptions options)
    {
        McpRelayValidation.RequireInstances(Label, options.Roots);

        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        List<CodeSemanticRoot> copies = [];
        foreach (CodeSemanticRoot item in options.Roots)
        {
            CodeSemanticRoot root = McpRelayValidation.NotNull(Label, item);
            if (string.IsNullOrEmpty(root.Name))
                throw new ArgumentException("Code semantic root Name is required", nameof(options));
            if (!names.Add(root.Name))
                throw new ArgumentException($"Duplicate code semantic root name: {root.Name}", nameof(options));
            if (string.IsNullOrEmpty(root.SolutionPath))
                throw new ArgumentException($"Code semantic root '{root.Name}' SolutionPath is required", nameof(options));
            if (!Path.IsPathFullyQualified(root.SolutionPath))
                throw new ArgumentException($"Code semantic root '{root.Name}' SolutionPath must be a fully qualified absolute path", nameof(options));

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(root.SolutionPath);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                throw new ArgumentException($"Code semantic root '{root.Name}' SolutionPath is not a valid path", nameof(options), ex);
            }

            string extension = Path.GetExtension(fullPath);
            if (!SolutionExtensions.Any(allowed => string.Equals(extension, allowed, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException($"Code semantic root '{root.Name}' SolutionPath must be a .sln, .slnx or .csproj file", nameof(options));

            copies.Add(new CodeSemanticRoot
            {
                Name = root.Name,
                SolutionPath = fullPath,
                Configuration = root.Configuration,
                Description = root.Description,
            });
        }

        return new CodeSemanticOptions { Roots = copies.AsReadOnly() };
    }
}

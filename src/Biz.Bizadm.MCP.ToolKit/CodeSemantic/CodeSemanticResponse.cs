using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Biz.Bizadm.MCP.ToolKit.CodeSemantic;

/// <summary>의미 분석 Tool 응답이 함께 쓰는 상수와 JSON 조각</summary>
internal static class CodeSemanticResponse
{
    public const int MaxChars = 50_000;
    public const int DefaultLimit = 25;
    public const int MinLimit = 1;
    public const int MaxLimit = 100;
    public const string TargetExtension = ".cs";

    public static readonly JsonSerializerOptions JsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static JsonObject Excluded(int outsideRoot, int generated, int metadata) => new()
    {
        ["outsideRoot"] = outsideRoot,
        ["generated"] = generated,
        ["metadata"] = metadata,
    };

    public static bool IsTargetFile(string? path)
        => path is not null && string.Equals(Path.GetExtension(path), TargetExtension, StringComparison.OrdinalIgnoreCase);
}

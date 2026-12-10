using System.Text;
using System.Text.Json.Nodes;

using Biz.Bizadm.MCP.ToolKit.CodeAnalysis;
using Biz.Bizadm.MCP.ToolKit.Tools.CodeAnalysis;

namespace Biz.Bizadm.MCP.ToolKit.Tests.CodeAnalysis;

/// <summary>시험마다 따로 만들고 지우는 임시 루트 폴더</summary>
internal sealed class TempCodeRoot : IDisposable
{
    public TempCodeRoot()
    {
        FullPath = Path.Combine(Path.GetTempPath(), "code-analysis-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(FullPath);
    }

    public string FullPath { get; }

    public string Write(string relative, string content)
    {
        string full = Prepare(relative);
        File.WriteAllText(full, content, new UTF8Encoding(false));
        return full;
    }

    public string WriteBytes(string relative, byte[] content)
    {
        string full = Prepare(relative);
        File.WriteAllBytes(full, content);
        return full;
    }

    /// <summary>첫 줄 <c>class Target { }</c>에 <c>//</c>로 시작하는 줄을 채워 바이트 수를 맞춘 ASCII 파일을 쓴다.</summary>
    public string WriteSized(string relative, long bytes, string firstLine = "class Target { }")
    {
        string full = Prepare(relative);
        StringBuilder builder = new((int)bytes);
        builder.Append(firstLine).Append('\n');
        long remaining = bytes - builder.Length;
        while (remaining > 0)
        {
            int chunk = remaining > 1002 ? 1000 : (int)remaining;
            builder.Append("//").Append('x', chunk - 3).Append('\n');
            remaining -= chunk;
        }

        File.WriteAllText(full, builder.ToString(), Encoding.ASCII);
        return full;
    }

    public CodeAnalysisTools CreateTool(string name = "main", string? description = null)
        => CodeAnalysisTestSupport.CreateTool((name, FullPath, description));

    public void Dispose()
    {
        if (!Directory.Exists(FullPath))
            return;
        foreach (string entry in Directory.EnumerateFileSystemEntries(FullPath, "*", SearchOption.AllDirectories))
            File.SetAttributes(entry, FileAttributes.Normal);
        Directory.Delete(FullPath, recursive: true);
    }

    private string Prepare(string relative)
    {
        string full = Path.Combine(FullPath, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        return full;
    }
}

internal static class CodeAnalysisTestSupport
{
    public const long SizeLimit = 5_242_880;

    public static CodeAnalysisTools CreateTool(params (string Name, string Path, string? Description)[] roots)
        => new(new CodeAnalysisOptions
        {
            Roots = [.. roots.Select(r => new CodeRoot { Name = r.Name, Path = r.Path, Description = r.Description })],
        });

    public static JsonNode Parse(string json) => JsonNode.Parse(json)!;

    public static string Lines(params string[] lines) => string.Join("\n", lines) + "\n";

    public static int CountDeclarations(JsonArray declarations)
        => declarations.Sum(d => 1 + (d!["members"] is JsonArray members ? CountDeclarations(members) : 0));

    /// <summary>선언 항목을 깊이 우선(소스 순서)으로 펼친다.</summary>
    public static List<(int Depth, JsonObject Item)> Flatten(JsonArray declarations, int depth = 0)
    {
        List<(int, JsonObject)> result = [];
        foreach (JsonNode? node in declarations)
        {
            JsonObject item = node!.AsObject();
            result.Add((depth, item));
            if (item["members"] is JsonArray members)
                result.AddRange(Flatten(members, depth + 1));
        }

        return result;
    }

    /// <summary>파일 범위 네임스페이스를 뺀 모든 선언 종류가 들어 있는 F1 파일(<c>Kinds.cs</c>)의 글</summary>
    public static readonly string KindsSource = Normalize("""
        using System;
        namespace Outer.Inner
        {
            /// <summary>doc</summary>
            [Serializable]
            [Obsolete]
            public class Alpha<T> where T : class
            {
                private int _field = 1;
                int implicitPrivate;
                public event Action Raised;
                public event Action Custom { add { } remove { } }
                public int Prop { get; set; }
                public int this[int index] { get { return index; } }
                public Alpha() { }
                ~Alpha() { }
                public void Method(int a)
                {
                }
                public static Alpha<T> operator +(Alpha<T> a, Alpha<T> b) { return a; }
                public static implicit operator int(Alpha<T> a) { return 0; }
                public delegate void Callback(int x);
                public class Nested
                {
                    public void Deep() { }
                }
            }
            public struct Beta { }
            public interface IGamma { void Do(); }
            public enum Delta { One = 1, Two }
            public record Eps(int X);
            public record struct Zeta(int X);
            public static class Ext
            {
                extension(string s)
                {
                    public bool IsEmpty() => s.Length == 0;
                }
            }
            public union Pet(int, string);
        }

        """);

    /// <summary>파일 범위 네임스페이스 F2 파일(<c>Scoped.cs</c>)의 글</summary>
    public static readonly string ScopedSource = Lines("namespace FS.Sub;", "", "class K { }");

    private static string Normalize(string text) => text.Replace("\r\n", "\n");
}

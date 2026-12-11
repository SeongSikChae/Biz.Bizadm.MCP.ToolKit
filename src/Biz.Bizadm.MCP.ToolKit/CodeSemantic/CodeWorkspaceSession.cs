using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;
using Microsoft.CodeAnalysis.Text;

namespace Biz.Bizadm.MCP.ToolKit.CodeSemantic;

/// <summary>열어 둔 작업 공간 하나와 열 때·갈아 끼울 때 기억한 디스크 상태. 호출이 쥐고 있는 동안은 닫지 않는다.</summary>
internal sealed class CodeWorkspaceSession
{
    private const string ProjectAssetsRelativePath = "obj/project.assets.json";

    // 읽지 못한 문서의 수정 시각. 실제 수정 시각과 같을 수 없어 다음 호출에서 다시 읽는다.
    private static readonly DateTime Unreadable = DateTime.MinValue;

    private readonly MSBuildWorkspace _workspace;
    private readonly Dictionary<string, DateTime?> _watchedFiles;
    private readonly HashSet<string> _csFiles;
    private readonly Dictionary<DocumentId, DocumentRecord> _documents;
    private readonly Lock _lifetimeGate = new();
    private int _holders;
    private bool _retired;
    private bool _disposed;

    private CodeWorkspaceSession(
        MSBuildWorkspace workspace,
        Solution solution,
        string rootFolder,
        IReadOnlyList<string> projectFolders,
        IReadOnlyList<string> warnings,
        Dictionary<string, DateTime?> watchedFiles,
        HashSet<string> csFiles,
        Dictionary<DocumentId, DocumentRecord> documents)
    {
        _workspace = workspace;
        Solution = solution;
        RootFolder = rootFolder;
        ProjectFolders = projectFolders;
        Warnings = warnings;
        GeneratedFolderPrefixes = [.. projectFolders.SelectMany(folder => new[] { "bin", "obj" }.Select(name => FolderPrefix(Path.Combine(folder, name))))];
        RootFolderPrefix = FolderPrefix(rootFolder);
        _watchedFiles = watchedFiles;
        _csFiles = csFiles;
        _documents = documents;
    }

    /// <summary>마지막으로 갈아 끼운 솔루션. 갈아 끼우는 호출은 루트별 잠금 안에서 한 번에 하나다.</summary>
    public Solution Solution { get; private set; }

    public Workspace Workspace => _workspace;

    public string RootFolder { get; }

    public string RootFolderPrefix { get; }

    public IReadOnlyList<string> ProjectFolders { get; }

    public IReadOnlyList<string> GeneratedFolderPrefixes { get; }

    public IReadOnlyList<string> Warnings { get; }

    /// <summary>루트의 솔루션 또는 프로젝트 파일을 열고 문서 글을 고정한다. 실패하면 만든 작업 공간을 닫고 예외를 그대로 던진다.</summary>
    public static async Task<CodeWorkspaceSession> OpenAsync(CodeSemanticRoot root, CancellationToken cancellationToken)
    {
        Dictionary<string, string> properties = [];
        if (!string.IsNullOrEmpty(root.Configuration))
            properties["Configuration"] = root.Configuration;

        MSBuildWorkspace workspace = MSBuildWorkspace.Create(properties);
        try
        {
            List<string> failures = [];
            bool collecting = true;
            workspace.RegisterWorkspaceFailedHandler(args =>
            {
                if (args.Diagnostic.Kind != WorkspaceDiagnosticKind.Failure)
                    return;
                lock (failures)
                {
                    if (collecting)
                        failures.Add(args.Diagnostic.Message);
                }
            });

            Solution solution;
            if (string.Equals(Path.GetExtension(root.SolutionPath), ".csproj", StringComparison.OrdinalIgnoreCase))
            {
                Project project = await workspace.OpenProjectAsync(root.SolutionPath, cancellationToken: cancellationToken).ConfigureAwait(false);
                solution = project.Solution;
            }
            else
            {
                solution = await workspace.OpenSolutionAsync(root.SolutionPath, cancellationToken: cancellationToken).ConfigureAwait(false);
            }

            string[] loadingFailures;
            lock (failures)
            {
                collecting = false;
                loadingFailures = [.. failures];
            }

            if (!solution.Projects.Any(project => project.Documents.Any(IsTargetDocument)))
                throw new InvalidOperationException("The opened projects contain no C# (.cs) documents.");

            Project[] projects = [.. solution.Projects.Where(project => project.FilePath is not null)];
            string[] projectFolders = [.. projects
                .Select(project => Path.GetDirectoryName(project.FilePath)!)
                .Distinct(StringComparer.OrdinalIgnoreCase)];
            string rootFolder = Path.GetDirectoryName(root.SolutionPath)!;

            List<string> warnings = [.. loadingFailures];
            HashSet<string> seenProjectFiles = new(StringComparer.OrdinalIgnoreCase);
            foreach (Project project in projects)
            {
                if (!seenProjectFiles.Add(project.FilePath!))
                    continue;
                if (!File.Exists(ProjectAssetsPath(project.FilePath!)))
                    warnings.Add($"Project is not restored (no {ProjectAssetsRelativePath}): {project.FilePath}");
            }

            Dictionary<string, DateTime?> watched = new(StringComparer.OrdinalIgnoreCase)
            {
                [root.SolutionPath] = Stamp(root.SolutionPath),
            };
            foreach (Project project in projects)
            {
                watched[project.FilePath!] = Stamp(project.FilePath!);
                string assets = ProjectAssetsPath(project.FilePath!);
                watched[assets] = Stamp(assets);
            }

            HashSet<string> csFiles = EnumerateCsFiles(projectFolders);

            Dictionary<DocumentId, DocumentRecord> documents = [];
            foreach (Project project in solution.Projects)
            {
                foreach (Document document in project.Documents.Where(IsTargetDocument))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    string path = document.FilePath!;
                    DateTime? stamp = Stamp(path);
                    bool existed = stamp is not null;
                    try
                    {
                        SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
                        if (existed)
                        {
                            // 다른 프로세스가 파일을 잠그고 있으면 Roslyn은 예외 없이 빈 글을 돌려준다. 파일은 비어 있지 않은데 글이 비었으면 읽지 못한 것으로 본다.
                            if (text.Length == 0 && new FileInfo(path).Length > 0)
                                stamp = Unreadable;
                            else
                                solution = solution.WithDocumentText(document.Id, text);
                        }
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        stamp = Unreadable;
                        existed = true;
                    }

                    documents[document.Id] = new DocumentRecord(path) { Stamp = stamp, ExistedLast = existed };
                }
            }

            return new CodeWorkspaceSession(workspace, solution, rootFolder, projectFolders, warnings, watched, csFiles, documents);
        }
        catch
        {
            workspace.Dispose();
            throw;
        }
    }

    /// <summary>감시 파일·.cs 목록이 바뀌었거나, 열 때나 마지막으로 갈아 끼울 때 디스크에 있던 문서 파일이 없어졌으면 true다.</summary>
    public bool NeedsReopen()
    {
        foreach ((string path, DateTime? stamp) in _watchedFiles)
        {
            if (Stamp(path) != stamp)
                return true;
        }

        if (!_csFiles.SetEquals(EnumerateCsFiles(ProjectFolders)))
            return true;

        foreach (DocumentRecord record in _documents.Values)
        {
            if (record.ExistedLast && !File.Exists(record.Path))
                return true;
        }

        return false;
    }

    /// <summary>수정 시각이 기억한 값과 다른 문서를 디스크 글로 갈아 끼운다. 읽지 못한 문서는 그대로 두고 다음 호출에서 다시 읽는다.</summary>
    public async Task RefreshDocumentsAsync(CancellationToken cancellationToken)
    {
        foreach ((DocumentId id, DocumentRecord record) in _documents)
        {
            cancellationToken.ThrowIfCancellationRequested();

            DateTime? current = Stamp(record.Path);
            if (current is null || current == record.Stamp)
                continue;

            SourceText? text = await TryReadTextAsync(record.Path, cancellationToken).ConfigureAwait(false);
            if (text is null)
                continue;

            Solution = Solution.WithDocumentText(id, text);
            record.Stamp = current;
            record.ExistedLast = true;
        }
    }

    /// <summary>호출이 이 작업 공간을 쥔다. 이미 닫기로 한 작업 공간이면 false다.</summary>
    public bool TryHold()
    {
        lock (_lifetimeGate)
        {
            if (_retired)
                return false;
            _holders++;
            return true;
        }
    }

    public void ReleaseHold()
    {
        bool dispose;
        lock (_lifetimeGate)
        {
            _holders--;
            dispose = _retired && _holders == 0 && !_disposed;
            if (dispose)
                _disposed = true;
        }

        if (dispose)
            _workspace.Dispose();
    }

    /// <summary>더는 새 호출이 쥐지 못하게 하고, 쥔 호출이 없으면 바로, 있으면 마지막 호출이 놓을 때 닫는다.</summary>
    public void Retire()
    {
        bool dispose;
        lock (_lifetimeGate)
        {
            _retired = true;
            dispose = _holders == 0 && !_disposed;
            if (dispose)
                _disposed = true;
        }

        if (dispose)
            _workspace.Dispose();
    }

    private static bool IsTargetDocument(Document document) => CodeSemanticResponse.IsTargetFile(document.FilePath);

    private static string FolderPrefix(string folder)
        => Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

    private static string ProjectAssetsPath(string projectFile)
        => Path.Combine(Path.GetDirectoryName(projectFile)!, "obj", "project.assets.json");

    private static DateTime? Stamp(string path)
    {
        DateTime written = File.GetLastWriteTimeUtc(path);
        return written == MissingFileStamp ? null : written;
    }

    private static readonly DateTime MissingFileStamp = DateTime.FromFileTimeUtc(0);

    // 열 때 Roslyn이 읽는 방식(BOM, 엄격한 UTF-8, 시스템 ANSI 순)과 같게 읽는다. SourceText.From(stream)은 BOM이 없으면 UTF-8로만 읽어 열 때와 다른 글이 된다.
    private static async Task<SourceText?> TryReadTextAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            TextAndVersion loaded = await new FileTextLoader(path, defaultEncoding: null)
                .LoadTextAndVersionAsync(new LoadTextOptions(SourceHashAlgorithm.Sha256), cancellationToken)
                .ConfigureAwait(false);
            return loaded.Text;
        }
        // FileTextLoader는 100MiB를 넘는 파일에 IOException이 아닌 InvalidDataException을 던진다.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    // 프로젝트 폴더마다 그 아래 .cs 파일을 모으되, 그 폴더 바로 아래의 bin·obj 폴더는 들어가지 않는다
    private static HashSet<string> EnumerateCsFiles(IReadOnlyList<string> projectFolders)
    {
        HashSet<string> files = new(StringComparer.Ordinal);
        foreach (string folder in projectFolders)
            Collect(folder, topLevel: true, files);
        return files;
    }

    private static readonly EnumerationOptions ListingOptions = new() { AttributesToSkip = 0 };

    private static void Collect(string folder, bool topLevel, HashSet<string> files)
    {
        if (!Directory.Exists(folder))
            return;

        foreach (string file in Directory.EnumerateFiles(folder, "*", ListingOptions))
        {
            if (CodeSemanticResponse.IsTargetFile(file))
                files.Add(file);
        }

        foreach (string child in Directory.EnumerateDirectories(folder, "*", ListingOptions))
        {
            string name = Path.GetFileName(child);
            if (topLevel && (string.Equals(name, "bin", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "obj", StringComparison.OrdinalIgnoreCase)))
                continue;
            Collect(child, topLevel: false, files);
        }
    }

    private sealed class DocumentRecord(string path)
    {
        public string Path { get; } = path;

        public DateTime? Stamp { get; set; }

        public bool ExistedLast { get; set; }
    }
}

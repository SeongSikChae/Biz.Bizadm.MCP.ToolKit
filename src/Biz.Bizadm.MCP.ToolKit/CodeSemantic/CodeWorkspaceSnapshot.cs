using Microsoft.CodeAnalysis;

namespace Biz.Bizadm.MCP.ToolKit.CodeSemantic;

/// <summary>한 호출이 쓰는 솔루션 스냅숏. 놓기 전까지 그 작업 공간은 닫히지 않는다.</summary>
internal sealed class CodeWorkspaceSnapshot : IDisposable
{
    private CodeWorkspaceSession? _session;

    public CodeWorkspaceSnapshot(CodeWorkspaceSession session)
    {
        _session = session;
        Solution = session.Solution;
        Workspace = session.Workspace;
        RootFolder = session.RootFolder;
        RootFolderPrefix = session.RootFolderPrefix;
        ProjectFolders = session.ProjectFolders;
        GeneratedFolderPrefixes = session.GeneratedFolderPrefixes;
        Warnings = session.Warnings;
    }

    public Solution Solution { get; }

    public Workspace Workspace { get; }

    /// <summary>루트의 솔루션 또는 프로젝트 파일이 있는 폴더</summary>
    public string RootFolder { get; }

    /// <summary>루트 폴더 경로 뒤에 구분자를 붙인 것. 어느 위치가 루트 폴더 아래인지 견줄 때 쓴다.</summary>
    public string RootFolderPrefix { get; }

    public IReadOnlyList<string> ProjectFolders { get; }

    /// <summary>프로젝트 폴더 바로 아래의 <c>bin</c>·<c>obj</c> 폴더 경로 뒤에 구분자를 붙인 것</summary>
    public IReadOnlyList<string> GeneratedFolderPrefixes { get; }

    /// <summary>프로젝트 로딩 실패와 복원되지 않은 프로젝트를 알리는 문자열들</summary>
    public IReadOnlyList<string> Warnings { get; }

    public void Dispose() => Interlocked.Exchange(ref _session, null)?.ReleaseHold();
}

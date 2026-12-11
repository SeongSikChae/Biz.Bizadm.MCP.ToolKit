namespace Biz.Bizadm.MCP.ToolKit.CodeSemantic;

/// <summary>소스 위치를 결과에 넣을지, 어느 이유로 뺄지 가른 결과</summary>
internal enum CodeLocationKind
{
    /// <summary>결과에 넣는다.</summary>
    Included,

    /// <summary>생성 파일 위치: 소스 생성기 문서이거나 프로젝트 폴더 바로 아래 bin·obj 폴더 아래</summary>
    Generated,

    /// <summary>생성 파일 위치가 아니면서 루트 폴더 아래가 아닌 위치</summary>
    OutsideRoot,
}

/// <summary>소스 위치를 <see cref="CodeLocationKind"/>으로 가른다. 파일 이름 규칙은 쓰지 않는다.</summary>
internal static class CodeLocationClassifier
{
    /// <summary>생성 파일 위치를 먼저 가르므로, 루트 밖 프로젝트의 obj 아래는 생성 파일 위치다.</summary>
    /// <param name="snapshot">위치가 속한 스냅숏</param>
    /// <param name="filePath">위치의 소스 파일 경로(<c>Location.SourceTree.FilePath</c>)</param>
    /// <param name="inSourceGeneratedDocument">위치의 문서가 소스 생성기 문서인가</param>
    public static CodeLocationKind Classify(CodeWorkspaceSnapshot snapshot, string? filePath, bool inSourceGeneratedDocument)
    {
        if (inSourceGeneratedDocument)
            return CodeLocationKind.Generated;
        if (string.IsNullOrEmpty(filePath) || !Path.IsPathFullyQualified(filePath))
            return CodeLocationKind.OutsideRoot;

        foreach (string prefix in snapshot.GeneratedFolderPrefixes)
        {
            if (filePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return CodeLocationKind.Generated;
        }

        return filePath.StartsWith(snapshot.RootFolderPrefix, StringComparison.OrdinalIgnoreCase)
            ? CodeLocationKind.Included
            : CodeLocationKind.OutsideRoot;
    }
}

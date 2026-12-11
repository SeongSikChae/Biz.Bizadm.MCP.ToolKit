using ModelContextProtocol;

namespace Biz.Bizadm.MCP.ToolKit.CodeSemantic;

/// <summary>루트마다 작업 공간 하나를 열어 두고 호출마다 디스크 변경을 맞춘 스냅숏을 내준다. 닫으면 열린 작업 공간을 모두 닫고 진행 중인 열기는 취소한다.</summary>
internal sealed class CodeWorkspaceCache : IDisposable
{
    private static readonly TimeSpan DisposeWait = TimeSpan.FromSeconds(10);

    private readonly Dictionary<string, RootState> _states;
    private volatile bool _disposed;

    public CodeWorkspaceCache(CodeSemanticOptions options)
    {
        _states = options.Roots.ToDictionary(root => root.Name, root => new RootState(root), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>열기가 시작할 때 맨 먼저 기다리는 함수(루트 이름, 열기의 취소 토큰). 시험이 열기를 붙잡거나 시작을 알아채는 데 쓰며 운영 코드는 설정하지 않는다.</summary>
    public Func<string, CancellationToken, Task>? OpenGate { get; set; }

    /// <summary>시작한 열기 수. 취소·실패한 열기도 센다.</summary>
    public int OpenCount(string rootName)
    {
        RootState state = GetState(rootName);
        lock (state.Gate)
            return state.OpenCount;
    }

    /// <summary>시작한 열기 가운데 끝난 수. 성공·실패·취소를 모두 세고, 상태에 결과를 넣거나 정리를 마친 뒤에 센다.</summary>
    public int OpenEndCount(string rootName)
    {
        RootState state = GetState(rootName);
        lock (state.Gate)
            return state.OpenEndCount;
    }

    /// <summary>열린 작업 공간이 있는가</summary>
    public bool IsLoaded(string rootName)
    {
        RootState state = GetState(rootName);
        lock (state.Gate)
            return state.Current is not null;
    }

    /// <summary>진행 중인 열기를 기다리는 호출 수</summary>
    public int WaiterCount(string rootName)
    {
        RootState state = GetState(rootName);
        lock (state.Gate)
            return state.Opening?.Waiters ?? 0;
    }

    /// <summary>호출 하나가 쓸 스냅숏을 돌려준다. 필요하면 열거나 다시 열고, 문서를 갈아 끼운다. 스냅숏은 다 쓰면 놓아야 한다.</summary>
    /// <exception cref="McpException">열기가 실패했다.</exception>
    public async Task<CodeWorkspaceSnapshot> GetSnapshotAsync(string rootName, CancellationToken cancellationToken)
    {
        RootState state = GetState(rootName);
        bool reopened = false;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            OpenOperation? pending = JoinOpening(state);
            if (pending is null)
            {
                (CodeWorkspaceSnapshot? snapshot, OpenOperation? reopen) = await RefreshAsync(state, allowReopen: !reopened, cancellationToken).ConfigureAwait(false);
                if (snapshot is not null)
                    return snapshot;
                if (reopen is not null)
                {
                    reopened = true;
                    pending = reopen;
                }
            }

            if (pending is not null)
                await WaitOpenAsync(state, pending, cancellationToken).ConfigureAwait(false);
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        List<OpenOperation> operations = [];
        foreach (RootState state in _states.Values)
        {
            OpenOperation? opening;
            CodeWorkspaceSession? current;
            lock (state.Gate)
            {
                opening = state.Opening;
                current = state.Current;
                state.Current = null;
                if (opening is not null)
                    opening.CancelRequested = true;
            }

            if (opening is not null)
            {
                operations.Add(opening);
                opening.Cts.Cancel();
            }

            current?.Retire();
        }

        foreach (OpenOperation operation in operations)
        {
            try
            {
                operation.Task.Wait(DisposeWait);
            }
            catch (AggregateException)
            {
            }
        }
    }

    private RootState GetState(string rootName)
        => _states.TryGetValue(rootName, out RootState? state)
            ? state
            : throw new ArgumentException($"Unknown code root '{rootName}'", nameof(rootName));

    // 진행 중인 열기가 있으면 그 열기를 기다리는 호출로 들어가고, 열린 작업 공간도 없으면 열기를 시작해 들어간다. 둘 다 아니면 null이다.
    private OpenOperation? JoinOpening(RootState state)
    {
        lock (state.Gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (state.Opening is { CancelRequested: false } opening)
            {
                opening.Waiters++;
                return opening;
            }

            if (state.Current is null)
            {
                OpenOperation started = StartOpen(state);
                started.Waiters++;
                return started;
            }

            return null;
        }
    }

    // 루트별 잠금 안에서 감시 파일·.cs 목록을 보고 필요하면 다시 열기를 시작하며, 아니면 문서를 갈아 끼워 스냅숏을 만든다.
    // 둘 다 null이면 그사이 상태가 바뀐 것이므로 처음부터 다시 한다.
    private async Task<(CodeWorkspaceSnapshot? Snapshot, OpenOperation? Reopen)> RefreshAsync(RootState state, bool allowReopen, CancellationToken cancellationToken)
    {
        await state.CheckLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            CodeWorkspaceSession session;
            lock (state.Gate)
            {
                if (state.Opening is { CancelRequested: false } || state.Current is null)
                    return (null, null);
                session = state.Current;
            }

            if (allowReopen && session.NeedsReopen())
            {
                lock (state.Gate)
                {
                    if (state.Current != session || state.Opening is { CancelRequested: false })
                        return (null, null);
                    OpenOperation started = StartOpen(state);
                    started.Waiters++;
                    return (null, started);
                }
            }

            await session.RefreshDocumentsAsync(cancellationToken).ConfigureAwait(false);

            lock (state.Gate)
            {
                if (state.Current != session || !session.TryHold())
                    return (null, null);
                return (new CodeWorkspaceSnapshot(session), null);
            }
        }
        finally
        {
            state.CheckLock.Release();
        }
    }

    // state.Gate를 쥔 채 부른다
    private OpenOperation StartOpen(RootState state)
    {
        OpenOperation operation = new();
        state.Opening = operation;
        state.OpenCount++;
        operation.Task = Task.Run(() => RunOpenAsync(state, operation));
        _ = operation.Task.ContinueWith(static task => _ = task.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        return operation;
    }

    private async Task<CodeWorkspaceSession> RunOpenAsync(RootState state, OpenOperation operation)
    {
        CancellationToken token = operation.Cts.Token;
        CodeWorkspaceSession? opened = null;
        Exception? failure = null;
        try
        {
            Func<string, CancellationToken, Task>? gate = OpenGate;
            if (gate is not null)
                await gate(state.Root.Name, token).ConfigureAwait(false);
            opened = await CodeWorkspaceSession.OpenAsync(state.Root, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            failure = ex;
        }

        CodeWorkspaceSession? discard = null;
        CodeWorkspaceSession? replaced = null;
        bool canceled;
        lock (state.Gate)
        {
            if (state.Opening == operation)
                state.Opening = null;

            canceled = operation.CancelRequested || _disposed || (opened is null && failure is null);
            if (canceled)
            {
                discard = opened;
            }
            else if (failure is not null)
            {
                replaced = state.Current;
                state.Current = null;
            }
            else
            {
                replaced = state.Current;
                state.Current = opened;
            }
        }

        discard?.Retire();
        replaced?.Retire();
        lock (state.Gate)
            state.OpenEndCount++;

        if (canceled)
            throw new OperationCanceledException(token);
        if (failure is not null)
            throw new McpException($"Code root '{state.Root.Name}' could not be opened: {failure.Message}", failure);
        return opened!;
    }

    private static async Task WaitOpenAsync(RootState state, OpenOperation operation, CancellationToken cancellationToken)
    {
        try
        {
            await operation.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            LeaveOpening(state, operation);
            throw;
        }
    }

    // 기다리던 호출이 취소되면 기다리는 호출 수를 줄이고, 하나도 남지 않으면 그 열기를 취소한다
    private static void LeaveOpening(RootState state, OpenOperation operation)
    {
        bool cancel = false;
        lock (state.Gate)
        {
            operation.Waiters--;
            if (operation.Waiters == 0 && !operation.CancelRequested && !operation.Task.IsCompleted)
            {
                operation.CancelRequested = true;
                cancel = true;
            }
        }

        if (cancel)
            operation.Cts.Cancel();
    }

    private sealed class RootState(CodeSemanticRoot root)
    {
        public CodeSemanticRoot Root { get; } = root;

        public Lock Gate { get; } = new();

        public SemaphoreSlim CheckLock { get; } = new(1, 1);

        public CodeWorkspaceSession? Current { get; set; }

        public OpenOperation? Opening { get; set; }

        public int OpenCount { get; set; }

        public int OpenEndCount { get; set; }
    }

    private sealed class OpenOperation
    {
        public CancellationTokenSource Cts { get; } = new();

        public Task<CodeWorkspaceSession> Task { get; set; } = null!;

        public int Waiters { get; set; }

        public bool CancelRequested { get; set; }
    }
}

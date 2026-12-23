namespace Meadowlark.Foundation.Actors;

/// <summary>What a node does beside its actors, until it stops: each thing on its own, and tried again until it is done.</summary>
internal sealed class NodeWork : IAsyncDisposable
{
    // About a minute's worth, by when it is more than a passing fault.
    public const int FailuresToReport = 10;

    private static readonly TimeSpan LongestDelay = TimeSpan.FromSeconds(30);

    private readonly CancellationTokenSource _stopping = new();
    private readonly Lock _gate = new();
    private readonly HashSet<Task> _running = [];
    private readonly NodeLink _link;
    private volatile TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public NodeWork(NodeLink link)
    {
        _link = link;
    }

    /// <summary>Stops all, which leaves what was not done for the next start.</summary>
    public async ValueTask DisposeAsync()
    {
        Task[] running;
        lock (_gate)
        {
            if (_stopping.IsCancellationRequested)
            {
                return;
            }

            _stopping.Cancel();
            running = [.. _running];
        }

        await Task.WhenAll(running).ConfigureAwait(false);
        _stopping.Dispose();
    }

    /// <summary>Gets a task that completes when a node next comes or goes.</summary>
    public Task Changed => _changed.Task;

    /// <summary>Has all that waits to be tried again be tried now, and often again, as a node came or went, so it may well work.</summary>
    public void TryAgainNow() =>
        Interlocked.Exchange(ref _changed, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).SetResult();

    /// <summary>Starts something, unless the node is stopping.</summary>
    /// <param name="work">What to do, given what stops it.</param>
    /// <param name="cancellationToken">Stops it before the node does.</param>
    public void Run(Func<CancellationToken, Task> work, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (_stopping.IsCancellationRequested)
            {
                return;
            }

            var stopping = CancellationTokenSource.CreateLinkedTokenSource(_stopping.Token, cancellationToken);
            var task = Task.Run(() => RunUntilStoppedAsync(work, stopping), CancellationToken.None);
            _running.Add(task);
            _ = task.ContinueWith(Forget, TaskScheduler.Default);
        }
    }

    /// <param name="attempt">Gives <see langword="null"/> once done, or a word for why not.</param>
    /// <param name="stopping">Ends the attempts.</param>
    public async Task TryUntilDoneAsync(Func<Task<string?>> attempt, CancellationToken stopping)
    {
        var delay = _link.Options.FirstRetryDelay;
        while (true)
        {
            // Taken before the attempt, which may not have seen what changes during it.
            var changed = _changed.Task;
            string? reason;
            try
            {
                reason = await attempt().ConfigureAwait(false);
            }
#pragma warning disable CA1031 // Whatever went wrong, what is to be done is saved, so trying again is all there is to do.
            catch (Exception error) when (!stopping.IsCancellationRequested)
#pragma warning restore CA1031
            {
                reason = error.GetType().Name;
            }

            if (reason is null)
            {
                return;
            }

            _link.CountRetried(reason);
            await changed.WaitAsync(delay, _link.Time, stopping).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            stopping.ThrowIfCancellationRequested();
            delay = changed.IsCompleted ? _link.Options.FirstRetryDelay : delay * 2 < LongestDelay ? delay * 2 : LongestDelay;
        }
    }

    private void Forget(Task task)
    {
        lock (_gate)
        {
            _running.Remove(task);
        }
    }

    private static async Task RunUntilStoppedAsync(Func<CancellationToken, Task> work, CancellationTokenSource stopping)
    {
        using (stopping)
        {
            try
            {
                await work(stopping.Token).ConfigureAwait(false);
            }
#pragma warning disable CA1031 // A store or broker may fail in its own way just then, which must not keep the node from stopping.
            catch (Exception) when (stopping.IsCancellationRequested)
#pragma warning restore CA1031
            {
                // What was left is saved, or not wanted any more.
            }
        }
    }
}

using System.Diagnostics;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.AppHost.Testing;

/// <summary>
/// Runs a host's entry point until it has built its host, and stops it there, before the host runs: the generic host
/// announces the host it built to <see cref="DiagnosticListener"/>, as <c>WebApplicationFactory</c> and the EF Core tools
/// rely on, and throwing <see cref="HostAbortedException"/> from that announcement unwinds the entry point.
/// </summary>
internal sealed class EntryPointRun : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
{
    private const string ListenerName = "Microsoft.Extensions.Hosting";
    private const string HostBuiltEvent = "HostBuilt";

    // Every host built in this process is announced to every observer, so each run hears only the hosts its own entry
    // point builds, wherever its awaits continue.
    private readonly AsyncLocal<bool> _inEntryPoint = new();
    private readonly TaskCompletionSource<IHost> _built = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lock _subscriptionsLock = new();
    private readonly List<IDisposable> _subscriptions = [];

    /// <summary>The host the entry point built, set once it has.</summary>
    public Task<IHost> Built => _built.Task;

    /// <summary>
    /// Runs <paramref name="entryPoint"/> with <paramref name="arguments"/> on a thread of its own and returns the host it
    /// builds; what the entry point throws before then is thrown here.
    /// </summary>
    /// <exception cref="InvalidOperationException">The entry point returned without building a host.</exception>
    /// <exception cref="TimeoutException">The entry point built no host within <paramref name="timeout"/>.</exception>
    public async Task<IHost> RunAsync(
        Func<string[], object?> entryPoint, string[] arguments, TimeSpan timeout, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        using var listeners = DiagnosticListener.AllListeners.Subscribe(this);
        try
        {
            var main = Task.Factory
                .StartNew(() => InvokeAsync(entryPoint, arguments), cancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default)
                .Unwrap();
            var first = await Task.WhenAny(_built.Task, main).WaitAsync(timeout, timeProvider, cancellationToken).ConfigureAwait(false);
            if (first == main)
            {
                // Throws what the entry point threw, such as a settings check's refusal.
                await main.ConfigureAwait(false);
                if (!_built.Task.IsCompleted)
                {
                    throw new InvalidOperationException("The entry point returned without building a host.");
                }
            }
            else
            {
                // The entry point unwinds from the announcement; what it throws then is ours.
                await main.WaitAsync(timeout, timeProvider, cancellationToken).ConfigureAwait(false);
            }

            return await _built.Task.ConfigureAwait(false);
        }
        finally
        {
            lock (_subscriptionsLock)
            {
                foreach (var subscription in _subscriptions)
                {
                    subscription.Dispose();
                }

                _subscriptions.Clear();
            }
        }
    }

    void IObserver<DiagnosticListener>.OnNext(DiagnosticListener value)
    {
        if (value.Name != ListenerName)
        {
            return;
        }

        lock (_subscriptionsLock)
        {
            _subscriptions.Add(value.Subscribe(this));
        }
    }

    void IObserver<KeyValuePair<string, object?>>.OnNext(KeyValuePair<string, object?> value)
    {
        if (!_inEntryPoint.Value || value.Key != HostBuiltEvent || value.Value is not IHost host)
        {
            return;
        }

        _built.TrySetResult(host);
        throw new HostAbortedException();
    }

    void IObserver<DiagnosticListener>.OnCompleted()
    {
    }

    void IObserver<DiagnosticListener>.OnError(Exception error)
    {
    }

    void IObserver<KeyValuePair<string, object?>>.OnCompleted()
    {
    }

    void IObserver<KeyValuePair<string, object?>>.OnError(Exception error)
    {
    }

    private async Task InvokeAsync(Func<string[], object?> entryPoint, string[] arguments)
    {
        _inEntryPoint.Value = true;
        try
        {
            // An async Main returns its task; a synchronous one, or the wrapper the compiler writes, returns at the end.
            if (entryPoint(arguments) is Task task)
            {
                await task.ConfigureAwait(false);
            }
        }
        catch (HostAbortedException) when (_built.Task.IsCompleted)
        {
            // Thrown from the announcement, to stop the entry point before it runs the host.
        }
    }
}

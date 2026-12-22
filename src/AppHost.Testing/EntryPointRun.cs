using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.AppHost.Testing;

/// <summary>
/// Represents one run of a host's entry point, which stops after the host is built and before it runs.
/// </summary>
/// <remarks>
/// The generic host writes a <c>HostBuilding</c> event and then a <c>HostBuilt</c> event to
/// <see cref="DiagnosticListener"/>, which <c>WebApplicationFactory</c> and the EF Core tools also rely on. The first
/// event gives the registrations; throwing <see cref="HostAbortedException"/> from the second unwinds the entry point.
/// </remarks>
internal sealed class EntryPointRun : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
{
    private const string ListenerName = "Microsoft.Extensions.Hosting";
    private const string HostBuildingEvent = "HostBuilding";
    private const string HostBuiltEvent = "HostBuilt";

    // Every observer receives the events of every host built in this process. This flag, which flows across awaits,
    // limits a run to the hosts its own entry point builds.
    private readonly AsyncLocal<bool> _inEntryPoint = new();
    private readonly TaskCompletionSource<BuiltHost> _built = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lock _subscriptionsLock = new();
    private readonly List<IDisposable> _subscriptions = [];
    private IServiceCollection? _services;
    private bool _stoppedListening;
    private bool _givenUp;

    /// <summary>
    /// Runs <paramref name="entryPoint"/> with <paramref name="arguments"/> on its own thread and returns the host it
    /// builds, with its registrations, or throws what the entry point throws before then. If the entry point builds a
    /// host after this method throws, the host is disposed before it runs.
    /// </summary>
    /// <exception cref="InvalidOperationException">The entry point returned without building a host.</exception>
    /// <exception cref="TimeoutException">The entry point built no host within <paramref name="timeout"/>.</exception>
    public async Task<BuiltHost> RunAsync(
        Func<string[], object?> entryPoint, string[] arguments, TimeSpan timeout, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        lock (_subscriptionsLock)
        {
            _subscriptions.Add(DiagnosticListener.AllListeners.Subscribe(this));
        }

        var main = Task.Factory
            .StartNew(() => InvokeAsync(entryPoint, arguments), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)
            .Unwrap();

        // Listens until the entry point ends, which can be after this method stops waiting for it.
        _ = main.ContinueWith(_ => StopListening(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        try
        {
            var first = await Task.WhenAny(_built.Task, main).WaitAsync(timeout, timeProvider, cancellationToken).ConfigureAwait(false);
            if (first == main)
            {
                // Throws what the entry point threw, such as a failed settings check.
                await main.ConfigureAwait(false);
                if (!_built.Task.IsCompleted)
                {
                    throw new InvalidOperationException("The entry point returned without building a host.");
                }
            }
            else
            {
                // The HostBuilt handler throws to unwind the entry point, and InvokeAsync catches that exception.
                await main.WaitAsync(timeout, timeProvider, cancellationToken).ConfigureAwait(false);
            }

            return await _built.Task.ConfigureAwait(false);
        }
        catch
        {
            GiveUp();
            throw;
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
            if (!_stoppedListening)
            {
                _subscriptions.Add(value.Subscribe(this));
            }
        }
    }

    void IObserver<KeyValuePair<string, object?>>.OnNext(KeyValuePair<string, object?> value)
    {
        if (!_inEntryPoint.Value)
        {
            return;
        }

        if (value is { Key: HostBuildingEvent, Value: IHostBuilder builder })
        {
            // The container is built from this collection, so it holds every registration once the host is built.
            builder.ConfigureServices((_, services) => _services = services);
            return;
        }

        if (value.Key != HostBuiltEvent || value.Value is not IHost host)
        {
            return;
        }

        _built.TrySetResult(new BuiltHost(host, _services ?? throw new InvalidOperationException("The host was built without announcing its registrations.")));
        if (Volatile.Read(ref _givenUp))
        {
            host.Dispose();
        }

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

    // This method and the HostBuilt handler can run in either order; the later one disposes the host. Disposing it twice
    // is harmless.
    private void GiveUp()
    {
        Volatile.Write(ref _givenUp, true);
        if (_built.Task.IsCompletedSuccessfully)
        {
            _built.Task.Result.Host.Dispose();
        }
    }

    private void StopListening()
    {
        lock (_subscriptionsLock)
        {
            _stoppedListening = true;
            foreach (var subscription in _subscriptions)
            {
                subscription.Dispose();
            }

            _subscriptions.Clear();
        }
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
        catch (HostAbortedException) when (_built.Task.IsCompleted || Volatile.Read(ref _givenUp))
        {
            // Thrown from the HostBuilt handler to stop the entry point before it runs the host.
        }
    }
}

namespace Meadowlark.Foundation.Hosting.RunOnce;

/// <summary>
/// Work a host does once before it stops, such as applying migrations or a scheduled import run as a container job.
/// It is resolved in a scope of its own.
/// </summary>
/// <remarks>
/// When it throws, the host stops and its <c>Run</c> rethrows, so the process exits with a non-zero code and whatever waits
/// on it does not go on.
/// </remarks>
public interface IRunOnceJob
{
    /// <summary>Does the work.</summary>
    Task RunAsync(CancellationToken cancellationToken);
}

using System.Diagnostics;

namespace Meadowlark.Foundation.Jobs;

/// <summary>Represents the span of one run of a job. A run canceled because the host stops ends with no outcome.</summary>
internal sealed class JobTrace : IDisposable
{
    // Null when nothing listens to the source.
    private readonly Activity? _activity;

    public JobTrace(Activity? activity)
    {
        _activity = activity;
    }

    public void Succeeded() => _activity?.SetTag("outcome", "succeeded");

    public void Failed(Exception exception) =>
        _activity?.SetTag("outcome", "failed").SetStatus(ActivityStatusCode.Error, exception.Message).AddException(exception);

    public void Dispose() => _activity?.Dispose();
}

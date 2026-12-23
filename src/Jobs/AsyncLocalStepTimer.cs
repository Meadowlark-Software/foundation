using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Jobs;

/// <summary>Represents a step timer that keeps the current run in an <see cref="AsyncLocal{T}"/>, so it follows the async flow.</summary>
internal sealed class AsyncLocalStepTimer : IStepTimer
{
    private readonly AsyncLocal<StepTimings?> _current = new();
    private readonly TimeProvider _time;

    public AsyncLocalStepTimer(TimeProvider time)
    {
        _time = time;
    }

    public StepTimings Start(string name, ILogger logger, TimeSpan slowAfter)
    {
        var outer = _current.Value is { Ended: false } under ? under : null;
        var timings = outer is null
            ? new StepTimings(new StepTimings.Run(name, logger, slowAfter, _time), string.Empty, null, _current)
            : new StepTimings(outer.Owner, outer.Prefix + name + ".", outer, _current);
        _current.Value = timings;
        return timings;
    }

    public void MarkCurrent(string stepName, string? note = null) => _current.Value?.Mark(stepName, note);
}

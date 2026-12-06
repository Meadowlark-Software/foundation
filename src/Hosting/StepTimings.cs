using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Hosting;

/// <summary>
/// A run or a section of one, started by <see cref="IStepTimer.Start"/>. A step ends when it is marked, so it is the
/// time since the mark before it in the same section. Disposing a run logs it, with the time after its last mark as
/// <c>rest</c>.
/// </summary>
/// <remarks>Steps run at once are still listed, each timed from its own section's previous mark.</remarks>
public sealed partial class StepTimings : IDisposable
{
    private readonly StepTimings? _outer;
    private readonly AsyncLocal<StepTimings?> _current;
    private long _last;

    internal StepTimings(Run owner, string prefix, StepTimings? outer, AsyncLocal<StepTimings?> current)
    {
        Owner = owner;
        Prefix = prefix;
        _outer = outer;
        _current = current;
        _last = owner.Time.GetTimestamp();
    }

    internal Run Owner { get; }

    internal string Prefix { get; }

    internal bool Ended { get; private set; }

    /// <summary>
    /// The steps marked in the whole run so far, in the order they ended, each named with the sections it is in, such as
    /// <c>prepare.skills</c>, and with <c>rest</c> last once the run has ended after its last mark.
    /// </summary>
    /// <remarks>
    /// The same list from a run and from any section of it. A copy, so a test can start a run, call the code that marks
    /// its steps, and check which steps it marked and with what notes.
    /// </remarks>
    public IReadOnlyList<TimedStep> Steps
    {
        get
        {
            lock (Owner.Steps)
            {
                return [.. Owner.Steps];
            }
        }
    }

    /// <summary>Ends a step: the time since the last mark of this section, or since it started.</summary>
    /// <param name="stepName">The step's name within its section.</param>
    /// <param name="note">A word on how the step went, such as "cold" for a cache that had to be read.</param>
    public void Mark(string stepName, string? note = null)
    {
        var now = Owner.Time.GetTimestamp();
        var took = Owner.Time.GetElapsedTime(_last, now);
        _last = now;
        Owner.Add(new TimedStep(Prefix + stepName, took, note));
    }

    /// <summary>Ends the section, or ends and logs the run.</summary>
    public void Dispose()
    {
        if (Ended)
        {
            return;
        }

        Ended = true;
        _current.Value = _outer;
        if (_outer is not null)
        {
            return;
        }

        var rest = Owner.Time.GetElapsedTime(_last);
        if (rest > TimeSpan.Zero)
        {
            Owner.Add(new TimedStep("rest", rest, null));
        }

        var took = Owner.Time.GetElapsedTime(Owner.Started);
        var level = took > Owner.SlowAfter ? LogLevel.Information : LogLevel.Debug;
        if (Owner.Logger.IsEnabled(level))
        {
            var tookMs = Milliseconds(took);
            var steps = Describe(Steps);
            LogSteps(Owner.Logger, level, Owner.Name, tookMs, steps);
        }
    }

    /// <summary>
    /// The steps as the log line lists them, in the order each first ended: <c>skills=812 ms, inputs.quotes=4100 ms cold</c>.
    /// A step marked more than once is listed once, with its times added up, how many there were and its notes:
    /// <c>sweeps=3200 ms x24 cold/warm</c>.
    /// </summary>
    internal static string Describe(IEnumerable<TimedStep> steps)
    {
        var text = new StringBuilder();
        foreach (var step in steps.GroupBy(s => s.Name, StringComparer.Ordinal))
        {
            if (text.Length > 0)
            {
                text.Append(", ");
            }

            var took = step.Aggregate(TimeSpan.Zero, (sum, s) => sum + s.Took);
            text.Append(CultureInfo.InvariantCulture, $"{step.Key}={Milliseconds(took)} ms");
            var count = step.Count();
            if (count > 1)
            {
                text.Append(CultureInfo.InvariantCulture, $" x{count}");
            }

            var notes = step.Select(s => s.Note).OfType<string>().Distinct(StringComparer.Ordinal).ToList();
            if (notes.Count > 0)
            {
                text.Append(' ').AppendJoin("/", notes);
            }
        }

        return text.ToString();
    }

    [LoggerMessage(Message = "Steps of {Run}, {TookMs} ms: {Steps}")]
    private static partial void LogSteps(ILogger logger, LogLevel level, string run, long tookMs, string steps);

    private static long Milliseconds(TimeSpan span) => (long)Math.Round(span.TotalMilliseconds);

    /// <summary>What a run's sections share.</summary>
    internal sealed class Run
    {
        public Run(string name, ILogger logger, TimeSpan slowAfter, TimeProvider time)
        {
            Name = name;
            Logger = logger;
            SlowAfter = slowAfter;
            Time = time;
            Started = time.GetTimestamp();
        }

        public string Name { get; }

        public ILogger Logger { get; }

        public TimeSpan SlowAfter { get; }

        public TimeProvider Time { get; }

        public long Started { get; }

        public List<TimedStep> Steps { get; } = [];

        public void Add(TimedStep step)
        {
            lock (Steps)
            {
                Steps.Add(step);
            }
        }
    }
}

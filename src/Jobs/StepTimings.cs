using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Jobs;

/// <summary>Represents a timed run, or a section of one, started by <see cref="IStepTimer.Start"/>.</summary>
/// <remarks>
/// Each step lasts from the previous mark in its section to its own. Disposing a run logs it, with the time after the
/// last mark as <c>rest</c>.
/// </remarks>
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

    /// <summary>Gets a copy of the steps marked so far in the whole run, in the order they ended.</summary>
    /// <remarks>
    /// Step names include their sections, such as <c>prepare.skills</c>. Once the run ends, <c>rest</c> is last. A run and
    /// its sections return the same list.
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

    /// <summary>Ends a step that started at this section's previous mark, or at its start.</summary>
    /// <param name="stepName">The step's name within its section.</param>
    /// <param name="note">A short note on the step, such as <c>cold</c> for a cache miss, or <see langword="null"/>.</param>
    public void Mark(string stepName, string? note = null)
    {
        var now = Owner.Time.GetTimestamp();
        var took = Owner.Time.GetElapsedTime(_last, now);
        _last = now;
        Owner.Add(new TimedStep(Prefix + stepName, took, note));
    }

    /// <summary>Ends the section, or ends the run and logs it.</summary>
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
    /// Formats the steps for the log, in the order each first ended: <c>skills=812 ms, inputs.quotes=4100 ms cold</c>. A
    /// step marked more than once is listed once, with its total time, count, and distinct notes:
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

    /// <summary>Represents the state that a run and its sections share.</summary>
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

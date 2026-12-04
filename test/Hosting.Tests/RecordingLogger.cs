using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Hosting.Tests;

/// <summary>A logger that keeps each entry's level and formatted message.</summary>
internal sealed class RecordingLogger : ILogger
{
    public LogLevel Enabled { get; set; } = LogLevel.Trace;

    public List<(LogLevel Level, string Message)> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= Enabled;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Entries.Add((logLevel, formatter(state, exception)));
}

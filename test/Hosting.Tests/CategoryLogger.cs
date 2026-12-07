using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Hosting.Tests;

/// <summary>Logs for <typeparamref name="T"/> into a <see cref="RecordingLogger"/>, for a class that takes a typed logger.</summary>
internal sealed class CategoryLogger<T> : ILogger<T>
{
    private readonly RecordingLogger _inner;

    public CategoryLogger(RecordingLogger inner)
    {
        _inner = inner;
    }

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => _inner.BeginScope(state);

    public bool IsEnabled(LogLevel logLevel) => _inner.IsEnabled(logLevel);

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        _inner.Log(logLevel, eventId, state, exception, formatter);
}

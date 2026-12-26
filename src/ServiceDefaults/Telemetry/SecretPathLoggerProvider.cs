using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using OpenTelemetry.Logs;

namespace Meadowlark.Foundation.ServiceDefaults.Telemetry;

/// <summary>
/// Provides a logger provider that logs nothing, and gives OpenTelemetry's provider the logger factory's scopes with
/// <see cref="SecretPaths"/> hidden in them.
/// </summary>
/// <remarks>
/// A log processor cannot change a record's scopes, and ASP.NET Core opens a request's scope, which holds its path, before
/// any middleware runs. The logger factory gives each provider its scopes in the order they are registered, so this one is
/// registered after OpenTelemetry's.
/// </remarks>
internal sealed class SecretPathLoggerProvider : ILoggerProvider, ISupportExternalScope
{
    private readonly SecretPaths _paths;
    private readonly Func<IEnumerable<OpenTelemetryLoggerProvider>> _exported;

    public SecretPathLoggerProvider(SecretPaths paths, Func<IEnumerable<OpenTelemetryLoggerProvider>> exported)
    {
        _paths = paths;
        _exported = exported;
    }

    public ILogger CreateLogger(string categoryName) => NullLogger.Instance;

    public void SetScopeProvider(IExternalScopeProvider scopeProvider)
    {
        var hiding = new SecretPathScopeProvider(scopeProvider, _paths);
        foreach (var provider in _exported())
        {
            ((ISupportExternalScope)provider).SetScopeProvider(hiding);
        }
    }

    public void Dispose()
    {
        // It holds nothing to release: the container owns OpenTelemetry's provider.
    }
}

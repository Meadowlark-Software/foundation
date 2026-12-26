using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.ServiceDefaults.Telemetry;

/// <summary>Provides the scopes of another provider with <see cref="SecretPaths"/> hidden in them.</summary>
internal sealed class SecretPathScopeProvider : IExternalScopeProvider
{
    private readonly IExternalScopeProvider _scopes;
    private readonly SecretPaths _paths;

    public SecretPathScopeProvider(IExternalScopeProvider scopes, SecretPaths paths)
    {
        _scopes = scopes;
        _paths = paths;
    }

    public void ForEachScope<TState>(Action<object?, TState> callback, TState state) =>
        _scopes.ForEachScope((scope, given) => callback(Shown(scope), given), state);

    public IDisposable Push(object? state) => _scopes.Push(state);

    private object? Shown(object? scope) => scope switch
    {
        IReadOnlyList<KeyValuePair<string, object?>> values => _paths.HideIn(values),
        IEnumerable<KeyValuePair<string, object?>> values => _paths.HideIn(values.ToList()),
        _ => _paths.HideIn(scope),
    };
}

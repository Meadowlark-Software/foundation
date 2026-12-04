using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Hosting.Tests;

/// <summary>
/// Scopes whose providers resolve the services given, plus a <see cref="ScopeMarker"/> of their own, so a test can tell
/// scopes apart without a real container.
/// </summary>
internal sealed class TestScopes : IServiceScopeFactory
{
    private readonly IReadOnlyDictionary<Type, object> _services;

    public TestScopes(params object[] services)
    {
        _services = services.ToDictionary(service => service.GetType());
    }

    public int Created { get; private set; }

    public int Disposed { get; private set; }

    public IServiceScope CreateScope()
    {
        Created++;
        return new Scope(this);
    }

    private sealed class Scope : IServiceScope, IServiceProvider
    {
        private readonly TestScopes _owner;
        private readonly ScopeMarker _marker = new();

        public Scope(TestScopes owner)
        {
            _owner = owner;
        }

        public IServiceProvider ServiceProvider => this;

        public object? GetService(Type serviceType) =>
            serviceType == typeof(ScopeMarker) ? _marker : _owner._services.GetValueOrDefault(serviceType);

        public void Dispose() => _owner.Disposed++;
    }
}

/// <summary>A different instance in each scope.</summary>
internal sealed class ScopeMarker;

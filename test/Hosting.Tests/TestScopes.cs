using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Hosting.Tests;

/// <summary>Scopes whose providers resolve the instances given, by their own type, and that count how many were made and disposed.</summary>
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

        public Scope(TestScopes owner)
        {
            _owner = owner;
        }

        public IServiceProvider ServiceProvider => this;

        public object? GetService(Type serviceType) => _owner._services.GetValueOrDefault(serviceType);

        public void Dispose() => _owner.Disposed++;
    }
}

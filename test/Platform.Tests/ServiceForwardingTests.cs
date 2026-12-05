using Meadowlark.Foundation.Platform.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Platform.Tests;

public sealed class ServiceForwardingTests
{
    [Fact]
    public void AForwardResolvesTheInstanceRegisteredForItsImplementation()
    {
        var catalog = new Catalog();
        var services = new ServiceCollection()
            .AddSingleton<Catalog>()
            .Forward<IPrices, Catalog>()
            .Forward<IStock, Catalog>();

        var forwards = services.Where(descriptor => descriptor.ServiceType != typeof(Catalog)).ToList();

        Assert.Equal(2, forwards.Count);
        Assert.All(forwards, forward => Assert.Same(catalog, forward.ImplementationFactory?.Invoke(new SingleInstanceProvider(catalog))));
    }

    [Theory]
    [InlineData(ServiceLifetime.Singleton)]
    [InlineData(ServiceLifetime.Scoped)]
    [InlineData(ServiceLifetime.Transient)]
    public void AForwardTakesItsImplementationsLifetime(ServiceLifetime lifetime)
    {
        IServiceCollection services = new ServiceCollection();
        services.Add(new ServiceDescriptor(typeof(Catalog), typeof(Catalog), lifetime));

        services.Forward<IPrices, Catalog>();

        var forward = Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IPrices));
        Assert.Equal(lifetime, forward.Lifetime);
        Assert.True(forward.IsForward());
    }

    [Fact]
    public void ForwardingToAnUnregisteredImplementationFails()
    {
        var error = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().Forward<IPrices, Catalog>());

        Assert.Contains("found 0 registrations", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnOrdinaryFactoryIsNotAForward()
    {
        var services = new ServiceCollection().AddSingleton<IPrices>(_ => new Catalog());

        Assert.False(Assert.Single(services).IsForward());
    }

    public interface IPrices;

    public interface IStock;

    public sealed class Catalog : IPrices, IStock;

    private sealed class SingleInstanceProvider : IServiceProvider
    {
        private readonly Catalog _catalog;

        public SingleInstanceProvider(Catalog catalog)
        {
            _catalog = catalog;
        }

        public object? GetService(Type serviceType) => serviceType == typeof(Catalog) ? _catalog : null;
    }
}

using Meadowlark.Foundation.Platform.DependencyInjection;
using Meadowlark.Foundation.Platform.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Platform.Tests;

public sealed class PlatformRegistrationTests
{
    [Theory]
    [InlineData(typeof(IFileSystem), typeof(PhysicalFileSystem))]
    [InlineData(typeof(IEnvironment), typeof(ProcessEnvironment))]
    [InlineData(typeof(IConsole), typeof(ProcessConsole))]
    public void EachSeamIsRegisteredAsASingletonType(Type service, Type implementation)
    {
        var services = new ServiceCollection().AddPlatformServices();

        var descriptor = Assert.Single(services, candidate => candidate.ServiceType == service);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.Equal(implementation, descriptor.ImplementationType);
    }

    [Fact]
    public void AnExistingRegistrationIsKept()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEnvironment, InMemoryEnvironment>();

        services.AddPlatformServices();

        Assert.Equal(typeof(InMemoryEnvironment), Assert.Single(services, d => d.ServiceType == typeof(IEnvironment)).ImplementationType);
    }
}

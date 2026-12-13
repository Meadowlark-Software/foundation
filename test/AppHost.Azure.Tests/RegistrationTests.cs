using Meadowlark.Foundation.AppHost.Azure.DependencyInjection;
using Meadowlark.Foundation.Architecture;
using Meadowlark.Foundation.Architecture.Xunit;

namespace Meadowlark.Foundation.AppHost.Azure.Tests;

public sealed class RegistrationTests
{
    [Fact]
    public Task TheRegistrationMethodRegistersEveryBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(typeof(IContainerAppJobRunner).Assembly.GetTypes(), services => services.AddAppHostAzureServices(), []),
        TestContext.Current.CancellationToken);
}

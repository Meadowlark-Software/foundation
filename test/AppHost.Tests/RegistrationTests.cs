using Meadowlark.Foundation.AppHost.DependencyInjection;
using Meadowlark.Foundation.Architecture;

namespace Meadowlark.Foundation.AppHost.Tests;

public sealed class RegistrationTests
{
    [Fact]
    public Task TheRegistrationMethodRegistersEveryBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(typeof(ISitePacker).Assembly.GetTypes(), services => services.AddAppHostServices(), []),
        TestContext.Current.CancellationToken);
}

using Meadowlark.Foundation.Architecture;
using Meadowlark.Foundation.Architecture.Xunit;
using Meadowlark.Foundation.Processes.Windows.DependencyInjection;
using Meadowlark.Foundation.Processes.Windows.Input.DependencyInjection;
using Meadowlark.Foundation.Processes.Windows.Input.Patch;

namespace Meadowlark.Foundation.Processes.Windows.Tests;

public sealed class RegistrationTests
{
    [Fact]
    public Task TheRegistrationMethodsRegisterEveryBehaviorType() =>
        ArchitectureAssert.PassesAsync(
            new RegistrationCheck(
                typeof(WindowsProcessManager).Assembly.GetTypes(),
                services => services.AddWindowsProcessServices().AddWindowsInputServices(),
                // It creates the two types that hold one session's state, and the caller disposes the session.
                composers: [typeof(InputPatcher)],
                exceptions: []),
            TestContext.Current.CancellationToken);
}

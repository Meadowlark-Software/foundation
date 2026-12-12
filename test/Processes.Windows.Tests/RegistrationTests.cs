using Meadowlark.Foundation.Architecture;
using Meadowlark.Foundation.Architecture.Xunit;
using Meadowlark.Foundation.Processes.Windows.DependencyInjection;
using Meadowlark.Foundation.Processes.Windows.Input.DependencyInjection;

namespace Meadowlark.Foundation.Processes.Windows.Tests;

public sealed class RegistrationTests
{
    private const string PatchNamespace = "Meadowlark.Foundation.Processes.Windows.Input.Patch";

    /// <summary>
    /// A delegate has no implementation type to register, so the one that opens a process is a lambda. The other two hold one
    /// session's state: the patcher makes them, and the caller disposes the session.
    /// </summary>
    private static readonly string[] Exceptions =
        [$"{PatchNamespace}.CreateRemoteProcess", $"{PatchNamespace}.KeyStatePatch", $"{PatchNamespace}.PatchedInputSession"];

    [Fact]
    public Task TheRegistrationMethodsRegisterEveryBehaviorType() =>
        ArchitectureAssert.PassesAsync(
            new RegistrationCheck(
                typeof(WindowsProcessManager).Assembly.GetTypes(),
                services => services.AddWindowsProcessServices().AddWindowsInputServices(),
                Exceptions),
            TestContext.Current.CancellationToken);
}

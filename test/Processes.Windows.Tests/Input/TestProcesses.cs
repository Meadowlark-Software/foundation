using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Provides the process manager and target that tests give <see cref="Processes.Windows.Input.Patch.RemoteProcess"/>.</summary>
internal static class TestProcesses
{
    /// <summary>Gets a process manager that uses the real environment.</summary>
    internal static IProcessManager Manager => new WindowsProcessManager(new ProcessEnvironment());

    /// <summary>Gets the ID of this test process, which the patch tests open as their target.</summary>
    internal static int SelfId { get; } = new ProcessEnvironment().ProcessId;
}

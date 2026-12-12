using Meadowlark.Foundation.Processes;
using Meadowlark.Foundation.Processes.Windows;
using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>The process manager a test hands <see cref="Processes.Windows.Input.Patch.RemoteProcess"/>.</summary>
internal static class TestProcesses
{
    /// <summary>A manager over the real environment, which is what an open in this suite needs.</summary>
    internal static IProcessManager Manager => new WindowsProcessManager(new ProcessEnvironment());

    /// <summary>This test process's id, which the patch tests open as their target.</summary>
    internal static int SelfId { get; } = new ProcessEnvironment().ProcessId;
}

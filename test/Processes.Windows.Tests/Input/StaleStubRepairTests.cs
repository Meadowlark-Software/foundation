using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Processes.Input;
using Meadowlark.Foundation.Processes.Windows.Input.Patch;
using NSubstitute;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Tests that opening a session restores a target that a terminated session left patched.</summary>
[Collection(PatchedUser32CollectionDefinition.Name)]
[SuppressMessage(
    "ApiDesign",
    "RS0030:Do not use banned APIs",
    Justification = "A stale stub is only observable in a real child process that maps user32.dll.")]
public sealed class StaleStubRepairTests
{
    [Fact]
    public async Task AStubAKilledSessionLeftIsRestoredFromThisProcessesImageAndTheNewSessionPatchesOverIt()
    {
        using var child = await StartChildAsync();
        using var self = Inputs.Processes(TestProcesses.Manager).Open(TestProcesses.SelfId);
        var pristine = self.Read(self.Resolve(self.Module("user32.dll"), "SetCursorPos").Address, OwnImageStubRepair.RestoreWindow);

        using (var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(child.Id))
        {
            var setCursorPos = target.Resolve(target.Module("user32.dll"), "SetCursorPos").Address;
            target.Write(setCursorPos, EntryStubs.ReturnTrue.Span);

            using var session = Inputs.Patches().Apply(target, Substitute.For<IPointer>(), Substitute.For<IKeyboard>(), new DiscretePoint(5, 5));

            Assert.Equal(["SetCursorPos"], session.Repaired);
        }

        using var after = Inputs.Processes(TestProcesses.Manager).Open(child.Id);
        Assert.Equal(pristine, after.Read(after.Resolve(after.Module("user32.dll"), "SetCursorPos").Address, OwnImageStubRepair.RestoreWindow));
    }

    [Fact]
    public void AStubInThisVeryProcessIsRefusedBecauseNoUnpatchedCopyExists()
    {
        using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);
        var setCursorPos = target.Resolve(target.Module("user32.dll"), "SetCursorPos");
        var original = target.Read(setCursorPos.Address, OwnImageStubRepair.RestoreWindow);
        var repair = new OwnImageStubRepair(Inputs.Processes(TestProcesses.Manager), new ProcessEnvironment());

        target.Write(setCursorPos.Address, EntryStubs.ReturnTrue.Span);

        try
        {
            var refused = Assert.Throws<InvalidOperationException>(
                () => repair.Repair(target, new Dictionary<string, ExportAddress> { ["SetCursorPos"] = setCursorPos }));

            Assert.Contains("the target is this process", refused.Message, StringComparison.Ordinal);
        }
        finally
        {
            target.Write(setCursorPos.Address, original);
        }
    }

    [Fact]
    public void AnUnpatchedTargetRestoresNothing()
    {
        using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);
        var setCursorPos = target.Resolve(target.Module("user32.dll"), "SetCursorPos");
        var repair = new OwnImageStubRepair(Inputs.Processes(TestProcesses.Manager), new ProcessEnvironment());

        Assert.Empty(repair.Repair(target, new Dictionary<string, ExportAddress> { ["SetCursorPos"] = setCursorPos }));
    }

    /// <summary>Starts a hidden child process and waits until it has loaded <c>user32.dll</c>.</summary>
    private static async Task<ChildProcess> StartChildAsync()
    {
        var process = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -Command Start-Sleep 60")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
        })!;

        var child = new ChildProcess(process);

        for (var attempt = 0; attempt < 100; attempt++)
        {
            process.Refresh();

            if (process.Modules.Cast<ProcessModule>().Any(module => string.Equals(module.ModuleName, "user32.dll", StringComparison.OrdinalIgnoreCase)))
            {
                return child;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), TimeProvider.System);
        }

        child.Dispose();
        throw new InvalidOperationException("The child process did not load user32.dll within 100 attempts.");
    }

    /// <summary>Represents a child process that is killed on disposal, even if an assertion fails.</summary>
    private sealed class ChildProcess(Process process) : IDisposable
    {
        public int Id => process.Id;

        public void Dispose()
        {
            if (!process.HasExited)
            {
                process.Kill();
                process.WaitForExit();
            }

            process.Dispose();
        }
    }
}

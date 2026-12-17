using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Restores patched exports from this process's own copy of <c>user32.dll</c>.</summary>
/// <remarks>
/// A system DLL loads at the same base in every process until reboot, so when the two images match in size and headers,
/// this process's bytes are the target's original bytes. A target that is this process has no second copy, so its stubs
/// are refused.
/// </remarks>
internal sealed class OwnImageStubRepair : IStaleStubRepair
{
    /// <summary>The number of bytes restored per export, which is more than the longest stub.</summary>
    public const int RestoreWindow = 32;

    /// <summary>The number of header bytes that must match for the two images to be the same file.</summary>
    public const int HeaderIdentityBytes = 1024;

    private readonly IRemoteProcessOpener _processes;
    private readonly IEnvironment _environment;

    public OwnImageStubRepair(IRemoteProcessOpener processes, IEnvironment environment)
    {
        _processes = processes;
        _environment = environment;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Repair(RemoteProcess target, IReadOnlyDictionary<string, ExportAddress> exports)
    {
        var stubbed = exports
            .Where(export => EntryStubs.IsStubbed(target.Read(export.Value.Address, EntryStubs.SignatureLength)))
            .Select(export => export.Key)
            .ToList();

        if (stubbed.Count == 0)
        {
            return [];
        }

        var left = $"{string.Join(", ", stubbed)} in pid {target.ProcessId} still hold(s) a patch's stub from a session " +
            "that ended without restoring, most often a killed run";

        if (target.ProcessId == _environment.ProcessId)
        {
            throw new InvalidOperationException(
                $"{left}, and the target is this process, so no unpatched copy exists to restore from. Nothing was written.");
        }

        using var self = _processes.Open(_environment.ProcessId);
        var mine = self.Module("user32.dll");
        var theirs = target.Module("user32.dll");

        if (mine.ImageSize != theirs.ImageSize ||
            !self.Read(mine.BaseAddress, HeaderIdentityBytes).AsSpan().SequenceEqual(target.Read(theirs.BaseAddress, HeaderIdentityBytes)))
        {
            throw new InvalidOperationException(
                $"{left}, and this process maps a different user32.dll build ({mine.ImageSize} against {theirs.ImageSize} " +
                "byte(s), or headers that differ), so its bytes are not the target's original. Nothing was written. Run " +
                "run the repair from a process with a matching user32.dll.");
        }

        foreach (var name in stubbed)
        {
            var original = self.Read(self.Resolve(mine, name).Address, RestoreWindow);
            target.Write(exports[name].Address, original);

            if (EntryStubs.IsStubbed(target.Read(exports[name].Address, EntryStubs.SignatureLength)))
            {
                throw new InvalidOperationException($"{name} in pid {target.ProcessId} still reads as a stub after its restore.");
            }
        }

        return stubbed;
    }
}

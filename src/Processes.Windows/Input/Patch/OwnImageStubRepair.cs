using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Repairs stubbed exports from this process's own mapping of the same <c>user32.dll</c>.</summary>
/// <remarks>
/// A system DLL maps at one base per boot, so this process's bytes are the target's original bytes once the two images
/// match in size and headers. A target that is this process has no second copy, so its stubs are refused.
/// </remarks>
internal sealed class OwnImageStubRepair : IStaleStubRepair
{
    /// <summary>How many bytes are copied per export: more than the longest stub, and all from the pristine image.</summary>
    public const int RestoreWindow = 32;

    /// <summary>How many header bytes must agree for the two mappings to be one file.</summary>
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

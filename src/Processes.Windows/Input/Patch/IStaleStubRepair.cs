namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Defines a method that restores functions a terminated session left patched.</summary>
public interface IStaleStubRepair
{
    /// <summary>Restores each export of a target whose head holds one of the <see cref="EntryStubs"/>.</summary>
    /// <param name="target">The target, opened for writing.</param>
    /// <param name="exports">The exports to check, by name.</param>
    /// <returns>The names of the restored exports, in the order given; empty if none was patched.</returns>
    /// <exception cref="InvalidOperationException">An export is patched and no trusted copy of its original code exists.</exception>
    IReadOnlyList<string> Repair(RemoteProcess target, IReadOnlyDictionary<string, ExportAddress> exports);
}

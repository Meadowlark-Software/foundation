namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Puts back the image's own code over entry points a killed session left stubbed.</summary>
public interface IStaleStubRepair
{
    /// <summary>Restores every named export of <paramref name="target"/> whose head holds one of <see cref="EntryStubs"/>.</summary>
    /// <param name="target">A process opened for writing.</param>
    /// <param name="exports">The exports to check, by name.</param>
    /// <returns>The names restored, in the order given; empty when none was stubbed.</returns>
    /// <exception cref="InvalidOperationException">A stub was found and no trustworthy copy of the original code exists.</exception>
    IReadOnlyList<string> Repair(RemoteProcess target, IReadOnlyDictionary<string, ExportAddress> exports);
}

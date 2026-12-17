namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Represents an export directory entry: code in this module, or a forwarder to another module's export.</summary>
/// <param name="Rva">
/// The function's relative virtual address, or, when <paramref name="Forwarder"/> is set, the location of the forwarder
/// string in the export directory.
/// </param>
/// <param name="Forwarder">
/// The forwarder string, such as <c>WIN32U.NtUserGetCursorPos</c>, or <see langword="null"/> if the export is a function in
/// this module.
/// </param>
/// <remarks>A forwarder's address is in the export table, so writing to it would corrupt the exports.</remarks>
internal readonly record struct ExportTarget(uint Rva, string? Forwarder)
{
    /// <summary>Gets a value indicating whether this export forwards to another module's export.</summary>
    public bool IsForwarder => Forwarder is not null;
}

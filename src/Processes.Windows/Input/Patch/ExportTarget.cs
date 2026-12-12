namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>What an export's directory entry names: code in this module, or another module's export.</summary>
/// <param name="Rva">
/// The export address table's value for this name. It is a function's RVA within its own module unless
/// <paramref name="Forwarder"/> is set, in which case it is an offset <i>inside the export directory</i> and is
/// meaningful only as the location of the forwarder string.
/// </param>
/// <param name="Forwarder">
/// The forwarder string, such as <c>WIN32U.NtUserGetCursorPos</c>, or <see langword="null"/> when the export is
/// a real function in this module.
/// </param>
/// <remarks>
/// A forwarder treated as an address points into the export table, where a write would corrupt the exports. The value
/// carries the distinction so a caller cannot forget to check it.
/// </remarks>
internal readonly record struct ExportTarget(uint Rva, string? Forwarder)
{
    /// <summary>Whether this export names another module's export instead of a function here.</summary>
    public bool IsForwarder => Forwarder is not null;
}

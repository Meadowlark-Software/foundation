namespace Meadowlark.Foundation.Processes;

/// <summary>Represents which of a process's windows to find.</summary>
/// <param name="WindowTitleFragment">Text the window's title contains, or <see langword="null"/> for the process's main window.</param>
public sealed record WindowTarget(string? WindowTitleFragment = null);

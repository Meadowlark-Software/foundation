namespace Meadowlark.Foundation.Processes;

/// <summary>Which of a process's windows to find.</summary>
/// <param name="WindowTitleFragment">Text the window's title contains, or <c>null</c> for the process's main window.</param>
public sealed record WindowTarget(string? WindowTitleFragment = null);

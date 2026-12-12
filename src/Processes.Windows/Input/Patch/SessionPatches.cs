namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>The patches a <see cref="PatchedInputSession"/> holds for its whole life, already applied.</summary>
/// <param name="Cursor">The <c>GetCursorPos</c> stub, re-aimed on every move.</param>
/// <param name="Recentring">The <c>SetCursorPos</c> stub, so the target cannot move the user's mouse.</param>
/// <param name="MouseLeave">
/// The <c>TrackMouseEvent</c> leave-strip, or <c>null</c> when the caller asked for the position half alone: that run
/// separates "the target takes its pointer position from its own cursor read" from "the target only computes one while it
/// has not been told the mouse left", which the three-patch set cannot tell apart.
/// </param>
internal sealed record SessionPatches(RemotePatch Cursor, RemotePatch Recentring, RemotePatch? MouseLeave);

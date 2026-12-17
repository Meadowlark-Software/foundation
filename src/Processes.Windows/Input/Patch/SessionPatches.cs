namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Represents the applied patches a <see cref="PatchedInputSession"/> holds for its lifetime.</summary>
/// <param name="Cursor">The <c>GetCursorPos</c> stub, rewritten on each move.</param>
/// <param name="Recentring">The <c>SetCursorPos</c> stub, which stops the target from moving the user's mouse.</param>
/// <param name="MouseLeave">
/// The <c>TrackMouseEvent</c> patch, or <see langword="null"/> if the caller did not ask to patch it.
/// </param>
internal sealed record SessionPatches(RemotePatch Cursor, RemotePatch Recentring, RemotePatch? MouseLeave);

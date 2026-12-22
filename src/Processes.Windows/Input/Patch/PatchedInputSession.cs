using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>
/// Represents a set of patches in a target process that make it read the cursor position and held keys that posted
/// messages mean.
/// </summary>
/// <remarks>
/// <para>
/// <c>GetCursorPos</c> returns <see cref="Aim"/>; <c>SetCursorPos</c> does nothing, so the target cannot move the user's
/// mouse; <c>TrackMouseEvent</c> no longer requests a mouse-leave message; and <c>GetKeyState</c> is patched while a
/// key is pressed or held.
/// </para>
/// <para>
/// <see cref="Dispose"/> restores every patch in reverse order. A session from <see cref="PatchedInputComposer.Open"/> then
/// closes the process it writes through; dispose any other session before the process it was given.
/// A session that is terminated leaves its target patched until the target exits; the next session restores the target
/// first, from this process's own copy of <c>user32.dll</c>, and lists what it restored in <see cref="Repaired"/>.
/// </para>
/// </remarks>
[SuppressMessage(
    "Naming",
    "CA1720:Identifier contains type name",
    Justification = "Pointer is the mouse pointer, a domain word rather than a type name.")]
public sealed class PatchedInputSession : IPatchedCursor, IDisposable
{
    /// <summary>Gets the names of the <c>user32</c> exports a session may patch, which <see cref="IStaleStubRepair"/> restores.</summary>
    public static IReadOnlyList<string> PatchedExports { get; } =
    [
        "GetCursorPos",
        "SetCursorPos",
        "GetKeyState",
        "TrackMouseEvent",
    ];

    /// <summary>The exports a session patches for its whole lifetime.</summary>
    /// <remarks>Listed separately because the order differs from <see cref="PatchedExports"/>.</remarks>
    private static readonly ImmutableArray<string> SessionExports = ["GetCursorPos", "SetCursorPos", "TrackMouseEvent"];

    private readonly SessionPatches _patches;
    private readonly KeyStatePatch _keyState;

    /// <summary>The exports patched for the session's lifetime; <c>GetKeyState</c> is patched only while a key is held.</summary>
    private readonly ImmutableArray<string> _applied;

    private RemoteProcess? _owned;

    private bool _disposed;

    internal PatchedInputSession(PatchedInputSessionArgs args)
    {
        var (patches, keyState, buttons, keys, aim, hover) = args;

        _patches = patches;
        _keyState = keyState;
        Aim = aim;

        Repaired = args.Repaired;
        _applied = patches.MouseLeave is null ? ["GetCursorPos", "SetCursorPos"] : SessionExports;

        Pointer = new PatchedPointer(buttons, this, hover);
        Keyboard = new PatchedKeyboard(keys, keyState);
    }

    /// <summary>Gets the cursor position the target reads, in virtual-screen pixels.</summary>
    /// <remarks>This is what <c>GetCursorPos</c> returns in the target, not the position of the user's mouse.</remarks>
    public DiscretePoint Aim { get; private set; }

    /// <summary>Gets the exports a terminated session left patched, which were restored before this session patched.</summary>
    public IReadOnlyList<string> Repaired { get; }

    /// <summary>Gets the pointer that posts mouse input and aims the patched cursor.</summary>
    public IPointer Pointer { get; }

    /// <summary>Gets the keyboard that posts key input and patches the key state while a key is held.</summary>
    public IKeyboard Keyboard { get; }

    /// <summary>Gets the exports this session currently has patched, in the order it patched them.</summary>
    public IReadOnlyList<string> Applied =>
        _keyState.IsApplied ? [.. _applied, "GetKeyState"] : _applied;

    /// <summary>Sets the cursor position the target reads.</summary>
    /// <param name="screen">The position, in virtual-screen pixels.</param>
    /// <exception cref="ObjectDisposedException">The session is disposed.</exception>
    /// <remarks>This method rewrites the patch in the target; it moves no cursor and posts no message.</remarks>
    public void AimCursorAt(DiscretePoint screen)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _patches.Cursor.Replace(EntryStubs.ReturnPoint(screen.X, screen.Y).Span);

        Aim = screen;
    }

    /// <summary>Describes each patched function in the target and which mouse buttons and modifier keys are down on this machine.</summary>
    /// <returns>The description, for a log.</returns>
    /// <remarks>A key the user physically holds is also read as held by the target.</remarks>
    public string Describe()
    {
        (string Name, int Key)[] machine = [("left button", 0x01), ("right button", 0x02), ("Shift", 0x10), ("Ctrl", 0x11), ("Alt", 0x12)];
        var down = machine.Where(input => (PatchNativeApi.GetAsyncKeyState(input.Key) & 0x8000) != 0).Select(input => input.Name).ToList();
        var patches = new[]
        {
            _patches.Cursor.Describe(),
            _patches.Recentring.Describe(),
            _patches.MouseLeave?.Describe() ?? "user32!TrackMouseEvent is not patched",
            _keyState.Describe(),
        };

        return $"{string.Join("; ", patches)}; down on this machine: {(down.Count == 0 ? "nothing" : string.Join(", ", down))}";
    }

    /// <summary>Makes the session close a process once <see cref="Dispose"/> has restored every patch.</summary>
    /// <param name="process">The process the session writes through.</param>
    internal void CloseWhenRestored(RemoteProcess process) => _owned = process;

    /// <summary>Restores every patch this session applied, in reverse order.</summary>
    /// <exception cref="System.ComponentModel.Win32Exception">
    /// At least one patch could not be restored. The rest were, and the exception is the first failure.
    /// </exception>
    /// <remarks>A call after one that failed tries again to restore the patches that are left.</remarks>
    public void Dispose()
    {
        _disposed = true;

        // The key state was patched last.
        PatchRestore.All(_keyState.Dispose, () => _patches.MouseLeave?.Restore(), _patches.Recentring.Restore, _patches.Cursor.Restore);

        // Reached only when every patch is restored: a call that tries again must still be able to write.
        _owned?.Dispose();
    }
}

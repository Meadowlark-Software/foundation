using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>
/// The patches that let a posted click be aimed and a posted key be read as held, applied for as long as a session
/// needs them.
/// </summary>
/// <remarks>
/// <para>
/// A posted button reaches an unfocused window, but the target reads the position from its own cursor, so this patches the
/// target to aim it. <c>GetCursorPos</c> is re-aimed per move; <c>SetCursorPos</c> is neutralized so the target cannot move
/// the user's mouse; <c>TrackMouseEvent</c>'s leave request is stripped; <c>GetKeyState</c> is patched per press by
/// <see cref="KeyStatePatch"/>.
/// </para>
/// <para>
/// <see cref="Dispose"/> restores every patch in reverse order. Every address is checked against the section table
/// first. A target left patched must be restored with <see cref="IStaleStubRepair"/> before a new session, or the stub
/// would be saved as the original. Dispose this before closing the handle that wrote it.
/// </para>
/// </remarks>
[SuppressMessage(
    "Naming",
    "CA1720:Identifier contains type name",
    Justification = "Pointer is the mouse pointer, a domain word rather than a type name.")]
public sealed class PatchedInputSession : IPatchedCursor, IDisposable
{
    /// <summary>
    /// The exports a session may patch, which is also the set <see cref="IStaleStubRepair"/> restores.
    /// </summary>
    /// <remarks>Includes <c>GetKeyState</c>, so a repair also clears a faked key.</remarks>
    public static IReadOnlyList<string> PatchedExports { get; } =
    [
        "GetCursorPos",
        "SetCursorPos",
        "GetKeyState",
        "TrackMouseEvent",
    ];

    /// <summary>
    /// The three a session applies for its whole life.
    /// </summary>
    /// <remarks>Named, not sliced: the two lists differ in order.</remarks>
    private static readonly ImmutableArray<string> SessionExports = ["GetCursorPos", "SetCursorPos", "TrackMouseEvent"];

    private readonly SessionPatches _patches;
    private readonly KeyStatePatch _keyState;

    /// <summary>The exports applied for the session's whole life; <c>GetKeyState</c> joins them only while held.</summary>
    private readonly ImmutableArray<string> _applied;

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

    /// <summary>Where the target currently believes the cursor is, in virtual-screen pixels.</summary>
    /// <remarks>
    /// This is what <c>GetCursorPos</c> answers inside the target, which is not where the user's mouse is. A
    /// caller reading it back is checking the aim rather than the mouse.
    /// </remarks>
    public DiscretePoint Aim { get; private set; }

    /// <summary>The exports a killed session had left stubbed, which were restored before this one patched.</summary>
    public IReadOnlyList<string> Repaired { get; }

    /// <summary>The pointer the target's own cursor read is patched for.</summary>
    public IPointer Pointer { get; }

    /// <summary>
    /// The keyboard whose presses stay posted and whose held key this session supplies.
    /// </summary>
    public IKeyboard Keyboard { get; }

    /// <summary>
    /// The exports this session has patched right now, in the order it patched them.
    /// </summary>
    /// <remarks>So a log can say what is currently untrue in the target.</remarks>
    public IReadOnlyList<string> Applied =>
        _keyState.IsApplied ? [.. _applied, "GetKeyState"] : _applied;

    /// <summary>Re-aims the patched cursor read, which is how a click is pointed somewhere.</summary>
    /// <param name="screen">Where the target should now believe the cursor is, in virtual-screen pixels.</param>
    /// <remarks>Rewrites twenty-one bytes in the target; no cursor moves and no message is posted.</remarks>
    public void AimCursorAt(DiscretePoint screen)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _patches.Cursor.Replace(EntryStubs.ReturnPoint(screen.X, screen.Y).Span);

        Aim = screen;
    }

    /// <summary>What the target holds at each patched entry and which of the machine's own inputs read as down.</summary>
    /// <remarks>The user's own state is here because a physically held key is read as held by the target.</remarks>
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

    /// <summary>Restores every patch this session applied, in the reverse of the order it applied them.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        // The reverse order, so that a failure part-way through leaves the target closer to its own code rather
        // than further from it. The key state goes first because it is the most recently applied.
        _keyState.Dispose();

        _patches.MouseLeave?.Restore();
        _patches.Recentring.Restore();
        _patches.Cursor.Restore();
    }
}

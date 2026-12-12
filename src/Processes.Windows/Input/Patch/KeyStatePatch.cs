namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Patches the target's <c>GetKeyState</c> for the life of a press or hold, one key at a time.</summary>
/// <remarks>
/// A posted key message is the event, but a program that polls the key state while it handles the action sees the real
/// keyboard unless the read is supplied. The stub reports the named key down and every other key released, and the
/// image's own function is written back when the hold ends.
/// </remarks>
internal sealed class KeyStatePatch : IPatchedKeyState, IDisposable
{
    private readonly RemoteProcess _target;
    private readonly ExportAddress _keyState;
    private readonly IRemotePatcher _patches;

    /// <summary>The <c>GetKeyState</c> stub while a key is held, or <c>null</c> when the image's own read is live.</summary>
    private RemotePatch? _patch;

    /// <summary>The virtual key the stub currently reports, or <c>null</c> when no hold is active.</summary>
    private int? _heldKey;

    private bool _disposed;

    /// <summary>Builds the patch over the target's resolved <c>GetKeyState</c>; nothing is written until a hold.</summary>
    /// <param name="target">The process the stub is written into.</param>
    /// <param name="keyState">The target's resolved <c>user32!GetKeyState</c>.</param>
    /// <param name="patches">Writes and restores the stub.</param>
    public KeyStatePatch(RemoteProcess target, ExportAddress keyState, IRemotePatcher patches)
    {
        _target = target;
        _keyState = keyState;
        _patches = patches;
    }

    /// <summary>Whether the stub is in the target right now.</summary>
    public bool IsApplied => _patch is not null;

    /// <inheritdoc />
    /// <remarks>
    /// Later holds rewrite the same patch, so the saved original stays the image's function and never a stub. One key at a
    /// time.
    /// </remarks>
    public void Hold(int virtualKey)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var stub = EntryStubs.HoldKeyState(virtualKey);

        if (_patch is null)
        {
            _patch = _patches.Apply(_target, _keyState.Address, stub.Span, "user32!GetKeyState");
        }
        else
        {
            _patch.Replace(stub.Span);
        }

        _heldKey = virtualKey;
    }

    /// <inheritdoc />
    /// <remarks>
    /// A release for a key other than the one held is ignored rather than restoring: two callers sharing one session
    /// would otherwise let the first release end the second's hold.
    /// </remarks>
    public void Release(int virtualKey)
    {
        if (_patch is null || _heldKey != virtualKey)
        {
            return;
        }

        _patch.Restore();
        _patch = null;
        _heldKey = null;
    }

    /// <summary>What the target holds at <c>GetKeyState</c> now, and the key this patch believes it is holding.</summary>
    public string Describe() =>
        "user32!GetKeyState holds " +
        $"{(EntryStubs.IsStubbed(_target.Read(_keyState.Address, EntryStubs.SignatureLength)) ? "a stub" : "the image's own bytes")}, " +
        $"holding {(_heldKey is { } key ? $"virtual key 0x{key:X2}" : "no key")}";

    /// <summary>Restores the image's own <c>GetKeyState</c> if a hold is still active.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _patch?.Restore();
        _patch = null;
        _heldKey = null;
    }
}

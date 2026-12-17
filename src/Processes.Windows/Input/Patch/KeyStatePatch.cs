namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Patches the target's <c>GetKeyState</c> for the life of a press or hold, with every held key down at once.</summary>
/// <remarks>
/// A posted key message is the event, but a program that polls the key state while it handles the action sees the real
/// keyboard unless the read is supplied. The stub reports each held key down and every other key released, so a modifier
/// held around a pressed key stays down through it, and the image's own function is written back when the last hold
/// ends.
/// </remarks>
internal sealed class KeyStatePatch : IPatchedKeyState, IDisposable
{
    private readonly RemoteProcess _target;
    private readonly ExportAddress _keyState;
    private readonly IRemotePatcher _patches;

    /// <summary>The virtual keys the stub reports, in the order they were held.</summary>
    private readonly List<int> _heldKeys = [];

    /// <summary>The <c>GetKeyState</c> stub while a key is held, or <c>null</c> when the image's own read is live.</summary>
    private RemotePatch? _patch;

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
    /// Later holds rewrite the same patch, so the saved original stays the image's function and never a stub. Every held
    /// set is written as a stub of one length, which is what lets the patch be rewritten in place.
    /// </remarks>
    /// <exception cref="InvalidOperationException"><see cref="EntryStubs.MaxHeldKeys"/> keys are already held.</exception>
    public void Hold(int virtualKey)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_heldKeys.Contains(virtualKey))
        {
            return;
        }

        if (_heldKeys.Count == EntryStubs.MaxHeldKeys)
        {
            throw new InvalidOperationException(
                $"{EntryStubs.MaxHeldKeys} keys are held already ({Keys()}), which is all the stub can report, so " +
                $"virtual key 0x{virtualKey:X2} cannot be held as well.");
        }

        var stub = EntryStubs.HoldKeyState([.. _heldKeys, virtualKey]);

        if (_patch is null)
        {
            _patch = _patches.Apply(_target, _keyState.Address, stub.Span, "user32!GetKeyState");
        }
        else
        {
            _patch.Replace(stub.Span);
        }

        _heldKeys.Add(virtualKey);
    }

    /// <inheritdoc />
    /// <remarks>A key not held is ignored, so one caller's release cannot end another's hold.</remarks>
    public void Release(int virtualKey)
    {
        if (_patch is null || !_heldKeys.Remove(virtualKey))
        {
            return;
        }

        if (_heldKeys.Count == 0)
        {
            _patch.Restore();
            _patch = null;

            return;
        }

        _patch.Replace(EntryStubs.HoldKeyState(_heldKeys).Span);
    }

    /// <summary>Says whether the target's <c>GetKeyState</c> holds a stub and which keys it reports.</summary>
    /// <returns>One line naming what <c>GetKeyState</c> holds and the keys held.</returns>
    public string Describe() =>
        "user32!GetKeyState holds " +
        $"{(EntryStubs.IsStubbed(_target.Read(_keyState.Address, EntryStubs.SignatureLength)) ? "a stub" : "the image's own bytes")}, " +
        $"holding {(_heldKeys.Count == 0 ? "no key" : Keys())}";

    /// <summary>Writes the image's own <c>GetKeyState</c> back and holds nothing more.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _patch?.Restore();
        _patch = null;
        _heldKeys.Clear();
    }

    private string Keys() => "virtual key(s) " + string.Join(", ", _heldKeys.Select(key => $"0x{key:X2}"));
}

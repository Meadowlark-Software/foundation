namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Patches the target's <c>GetKeyState</c> while any key is held, to report every held key as down.</summary>
/// <remarks>
/// A posted key message does not change the key state, so a program that polls it sees only the real keyboard. The stub
/// reports every key that is not held as up. The original function is restored when the last key is released.
/// </remarks>
internal sealed class KeyStatePatch : IPatchedKeyState, IDisposable
{
    private readonly RemoteProcess _target;
    private readonly ExportAddress _keyState;
    private readonly IRemotePatcher _patches;

    /// <summary>The virtual-key codes the stub reports as down, in the order they were held.</summary>
    private readonly List<int> _heldKeys = [];

    /// <summary>The <c>GetKeyState</c> patch, or <see langword="null"/> when no key is held.</summary>
    private RemotePatch? _patch;

    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="KeyStatePatch"/> class, without writing to the target.</summary>
    /// <param name="target">The process to patch, opened for writing.</param>
    /// <param name="keyState">The address of the target's <c>user32!GetKeyState</c>.</param>
    /// <param name="patches">The patcher that writes the stub.</param>
    public KeyStatePatch(RemoteProcess target, ExportAddress keyState, IRemotePatcher patches)
    {
        _target = target;
        _keyState = keyState;
        _patches = patches;
    }

    /// <summary>Gets a value indicating whether <c>GetKeyState</c> is currently patched.</summary>
    public bool IsApplied => _patch is not null;

    /// <inheritdoc />
    /// <remarks>
    /// Later holds rewrite the same patch, so that the saved original bytes are never a stub. The patch can be rewritten in
    /// place because the stub has the same length for every set of keys.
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
                $"Virtual key 0x{virtualKey:X2} cannot be held, because the maximum of {EntryStubs.MaxHeldKeys} keys are " +
                $"already held: {Keys()}. Release one first.");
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
    /// <remarks>A key that is not held is ignored, so releasing it does not release the keys that are.</remarks>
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

    /// <summary>Describes whether the target's <c>GetKeyState</c> holds a stub, and which keys are held.</summary>
    /// <returns>The description, read from the target.</returns>
    public string Describe() =>
        "user32!GetKeyState holds " +
        $"{(EntryStubs.IsStubbed(_target.Read(_keyState.Address, EntryStubs.SignatureLength)) ? "a stub" : "the original bytes")}, " +
        $"holding {(_heldKeys.Count == 0 ? "no key" : Keys())}";

    /// <summary>Releases every key and restores the original <c>GetKeyState</c>.</summary>
    /// <remarks>A call after one that failed tries again.</remarks>
    public void Dispose()
    {
        _disposed = true;
        _patch?.Restore();
        _patch = null;
        _heldKeys.Clear();
    }

    private string Keys() => "virtual key(s) " + string.Join(", ", _heldKeys.Select(key => $"0x{key:X2}"));
}

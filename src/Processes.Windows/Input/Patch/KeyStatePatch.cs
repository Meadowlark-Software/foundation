namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Patches the target's <c>GetKeyState</c> while a key is held, one key at a time.</summary>
/// <remarks>
/// A posted key message does not change the key state a program polls. While a key is held, the stub reports that key
/// as down and every other key as up; the original function is restored when the hold ends.
/// </remarks>
internal sealed class KeyStatePatch : IPatchedKeyState, IDisposable
{
    private readonly RemoteProcess _target;
    private readonly ExportAddress _keyState;
    private readonly IRemotePatcher _patches;

    /// <summary>The <c>GetKeyState</c> stub while a key is held, or <see langword="null"/> when no key is held.</summary>
    private RemotePatch? _patch;

    /// <summary>The virtual-key code the stub reports as down, or <see langword="null"/> when no key is held.</summary>
    private int? _heldKey;

    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="KeyStatePatch"/> class; nothing is written until a key is held.</summary>
    /// <param name="target">The process the stub is written into.</param>
    /// <param name="keyState">The address of <c>user32!GetKeyState</c> in the target.</param>
    /// <param name="patches">The patcher that writes and restores the stub.</param>
    public KeyStatePatch(RemoteProcess target, ExportAddress keyState, IRemotePatcher patches)
    {
        _target = target;
        _keyState = keyState;
        _patches = patches;
    }

    /// <summary>Gets a value indicating whether the stub is currently written in the target.</summary>
    public bool IsApplied => _patch is not null;

    /// <inheritdoc />
    /// <remarks>
    /// A later hold rewrites the same patch, so the saved original stays the image's function. Only one key is held at a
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
    /// <remarks>A release of a key other than the held key is ignored.</remarks>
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

    /// <summary>Describes whether the target's <c>GetKeyState</c> is patched and which key this patch holds.</summary>
    public string Describe() =>
        "user32!GetKeyState holds " +
        $"{(EntryStubs.IsStubbed(_target.Read(_keyState.Address, EntryStubs.SignatureLength)) ? "a stub" : "the image's own bytes")}, " +
        $"holding {(_heldKey is { } key ? $"virtual key 0x{key:X2}" : "no key")}";

    /// <summary>Restores the original <c>GetKeyState</c> if a key is still held.</summary>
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

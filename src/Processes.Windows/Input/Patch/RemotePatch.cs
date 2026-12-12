namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>
/// A range of the target's bytes that a patch replaced, with the bytes it replaced.
/// </summary>
/// <remarks>
/// <para>
/// The original is read before the first write and written back only by <see cref="Restore"/> or
/// <see cref="Dispose"/>. Restore is idempotent; a failed restore throws, since the target is left patched.
/// </para>
/// <para>
/// It does not verify the bytes are still its own: two patches at one address get whichever restore runs last.
/// </para>
/// </remarks>
public sealed class RemotePatch : IDisposable
{
    private readonly RemoteProcess _target;
    private readonly byte[] _original;
    private readonly string _what;

    private bool _restored;

    /// <param name="target">The process the patch was written into.</param>
    /// <param name="address">Where it was written, in the target's address space.</param>
    /// <param name="original">The bytes it replaced.</param>
    /// <param name="what">What was patched, for a message that names it.</param>
    public RemotePatch(RemoteProcess target, nint address, byte[] original, string what)
    {
        _target = target;
        Address = address;
        _original = original;
        _what = what;
    }

    /// <summary>Where the patch was written, in the target's address space.</summary>
    public nint Address { get; }

    /// <summary>What the bytes at <see cref="Address"/> were before the patch.</summary>
    public ReadOnlyMemory<byte> Original => _original;

    /// <summary>How many bytes the patch covers.</summary>
    public int Length => _original.Length;

    /// <summary>Whether <see cref="Restore"/> has run, so a caller can report rather than assume.</summary>
    public bool Restored => _restored;

    /// <summary>Puts different bytes at the same address, keeping the original this patch saved.</summary>
    /// <param name="replacement">The new bytes, which must be the same length as the patch already is.</param>
    /// <remarks>
    /// A re-aim must reuse this patch: a new patch would save the stub as its original and later "restore" it over the
    /// image's code. The length must match the owned range.
    /// </remarks>
    public void Replace(ReadOnlySpan<byte> replacement)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(replacement.Length, nameof(replacement));

        if (replacement.Length != Length)
        {
            throw new ArgumentException(
                $"This patch owns {Length} byte(s) at 0x{Address:X} and the replacement is {replacement.Length}. " +
                "The saved original is the range, so a different length has no original to come back to.",
                nameof(replacement));
        }

        if (_restored)
        {
            throw new InvalidOperationException(
                $"The patch at 0x{Address:X} has already been restored, so replacing its bytes now would leave " +
                "the target holding a stub that nothing will undo — the saved original has been written back and " +
                "this object reports itself restored.");
        }

        _target.Write(Address, replacement);
    }

    /// <summary>Puts the original bytes back, once.</summary>
    /// <remarks>
    /// Idempotent: a second call does nothing, so <c>using</c> plus an explicit <see cref="Restore"/> is safe.
    /// </remarks>
    public void Restore()
    {
        if (_restored)
        {
            return;
        }

        _restored = true;

        _target.Write(Address, _original);
    }

    /// <inheritdoc />
    public void Dispose() => Restore();

    /// <summary>What the target holds at this patch now, read rather than assumed.</summary>
    public string Describe() =>
        $"{_what} holds {(_target.Read(Address, Length).AsSpan().SequenceEqual(_original) ? "the image's own bytes" : "a stub")}";

    /// <summary>How the patch is named in a log or a failure.</summary>
    public override string ToString() =>
        $"{_what} at 0x{Address:X}, {Length} byte(s), {(_restored ? "restored" : "applied")}";
}

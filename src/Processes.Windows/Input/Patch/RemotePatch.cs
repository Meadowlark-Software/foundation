namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Represents a range of bytes in a target process that a patch replaced, and the original bytes.</summary>
/// <remarks>
/// <see cref="Restore"/> and <see cref="Dispose"/> write the original bytes back, and throw if they cannot. The patch does
/// not check that the range still holds its own bytes, so of two patches at one address, the last to restore wins.
/// </remarks>
public sealed class RemotePatch : IDisposable
{
    private readonly RemoteProcess _target;
    private readonly byte[] _original;
    private readonly string _what;

    private bool _restored;

    /// <summary>Initializes a new instance of the <see cref="RemotePatch"/> class.</summary>
    /// <param name="target">The process the patch was written into.</param>
    /// <param name="address">The address of the patch in the target process.</param>
    /// <param name="original">The bytes the patch replaced.</param>
    /// <param name="what">The name of the patched range in messages.</param>
    public RemotePatch(RemoteProcess target, nint address, byte[] original, string what)
    {
        _target = target;
        Address = address;
        _original = original;
        _what = what;
    }

    /// <summary>Gets the address of the patch in the target process.</summary>
    public nint Address { get; }

    /// <summary>Gets the bytes at <see cref="Address"/> before the patch.</summary>
    public ReadOnlyMemory<byte> Original => _original;

    /// <summary>Gets the number of bytes the patch covers.</summary>
    public int Length => _original.Length;

    /// <summary>Gets a value indicating whether the original bytes have been written back.</summary>
    public bool Restored => _restored;

    /// <summary>Writes different bytes over the patched range, keeping the saved original bytes.</summary>
    /// <param name="replacement">The new bytes, which must be <see cref="Length"/> bytes long.</param>
    /// <exception cref="ArgumentException">The length of <paramref name="replacement"/> is not <see cref="Length"/>.</exception>
    /// <exception cref="InvalidOperationException">The patch has been restored.</exception>
    /// <remarks>
    /// Use this method rather than a new patch at the same address, which would save the current patch as its original.
    /// </remarks>
    public void Replace(ReadOnlySpan<byte> replacement)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(replacement.Length, nameof(replacement));

        if (replacement.Length != Length)
        {
            throw new ArgumentException(
                $"The replacement is {replacement.Length} byte(s), but the patch at 0x{Address:X} is {Length} byte(s). The " +
                "lengths must match.",
                nameof(replacement));
        }

        if (_restored)
        {
            throw new InvalidOperationException(
                $"The patch at 0x{Address:X} has already been restored. Apply a new patch instead.");
        }

        _target.Write(Address, replacement);
    }

    /// <summary>Writes the original bytes back.</summary>
    /// <exception cref="System.ComponentModel.Win32Exception">The original bytes could not be written completely.</exception>
    /// <remarks>Calls after one that succeeded do nothing. A call after one that failed tries again.</remarks>
    public void Restore()
    {
        if (_restored)
        {
            return;
        }

        _target.Write(Address, _original);

        _restored = true;
    }

    /// <inheritdoc />
    public void Dispose() => Restore();

    /// <summary>Describes whether the target currently holds the original bytes or a stub.</summary>
    /// <returns>The description, read from the target.</returns>
    public string Describe() =>
        $"{_what} holds {(HoldsOriginal() ? "the original bytes" : "a stub")}";

    /// <summary>Determines whether the target currently holds the original bytes.</summary>
    internal bool HoldsOriginal() => _target.Read(Address, Length).AsSpan().SequenceEqual(_original);

    /// <summary>Returns a string that describes the patch.</summary>
    /// <returns>The patched range's name, address, length, and whether it is restored.</returns>
    public override string ToString() =>
        $"{_what} at 0x{Address:X}, {Length} byte(s), {(_restored ? "restored" : "applied")}";
}

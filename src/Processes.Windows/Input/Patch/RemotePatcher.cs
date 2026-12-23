using System.ComponentModel;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Writes a patch into a target, reading the original bytes first.</summary>
internal sealed class RemotePatcher : IRemotePatcher
{
    /// <inheritdoc />
    public RemotePatch Apply(
        RemoteProcess target,
        nint address,
        ReadOnlySpan<byte> replacement,
        string what)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(replacement.Length, nameof(replacement));
        ArgumentException.ThrowIfNullOrWhiteSpace(what);

        var original = target.Read(address, replacement.Length);
        var patch = new RemotePatch(target, address, original, what);

        try
        {
            target.Write(address, replacement);
        }
        catch (Win32Exception failure)
        {
            // A failed write may leave a mixture of old and new bytes, and the caller gets no patch to restore.
            Undo(patch, failure);

            throw;
        }

        return patch;
    }

    /// <summary>Writes the original bytes back if a failed write changed any of them.</summary>
    /// <exception cref="Win32Exception">The original bytes could not be written back.</exception>
    private static void Undo(RemotePatch patch, Win32Exception failure)
    {
        try
        {
            if (!patch.HoldsOriginal())
            {
                patch.Restore();
            }
        }
        catch (Exception undo) when (undo is Win32Exception or MemoryReadException)
        {
            // The part that refused the patch also refuses the original bytes, but it never changed.
            if (undo is MemoryReadException || !patch.HoldsOriginal())
            {
                throw new Win32Exception(
                    $"{failure.Message} The original bytes could not be written back: {undo.Message}", failure);
            }
        }
    }
}

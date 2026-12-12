namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Writes a patch through the target's write handle, reading the original first.</summary>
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
        catch
        {
            // A partial write may leave a mixture the caller must not be told was restored, so rethrow the original failure.
            throw;
        }

        return patch;
    }
}

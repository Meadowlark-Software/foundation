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

        // A failed write may leave a mixture of old and new bytes. It is not undone, so the caller must not assume it was.
        target.Write(address, replacement);

        return patch;
    }
}

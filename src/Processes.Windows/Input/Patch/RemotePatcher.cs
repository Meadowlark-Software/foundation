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

        target.Write(address, replacement);

        return patch;
    }
}

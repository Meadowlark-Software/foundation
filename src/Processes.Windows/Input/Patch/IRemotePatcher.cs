namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Writes a <see cref="RemotePatch"/> into a target, keeping the bytes it replaced.</summary>
public interface IRemotePatcher
{
    /// <summary>Replaces <paramref name="replacement"/> bytes at <paramref name="address"/> and keeps the old ones.</summary>
    /// <param name="target">An open target, which must have been opened for writing.</param>
    /// <param name="address">Where to write, in the target.</param>
    /// <param name="replacement">The bytes to put there; its length is the range the patch owns.</param>
    /// <param name="what">How the range is described in a failure, such as <c>user32!GetCursorPos</c>.</param>
    /// <returns>The patch, which restores the original when it is disposed.</returns>
    /// <remarks>Reads first: an address that cannot be read cannot be restored.</remarks>
    RemotePatch Apply(
        RemoteProcess target,
        nint address,
        ReadOnlySpan<byte> replacement,
        string what);
}

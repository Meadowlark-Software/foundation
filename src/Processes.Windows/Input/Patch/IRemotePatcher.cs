namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Defines a method that writes a <see cref="RemotePatch"/> into a target process.</summary>
public interface IRemotePatcher
{
    /// <summary>Writes bytes at an address in a target process and keeps the bytes they replace.</summary>
    /// <param name="target">The target, opened for writing.</param>
    /// <param name="address">The address in the target to write to.</param>
    /// <param name="replacement">The bytes to write; their length is the length of the patch.</param>
    /// <param name="what">The name of the patched range in error messages, such as <c>user32!GetCursorPos</c>.</param>
    /// <returns>The patch, which restores the original bytes when it is disposed.</returns>
    /// <exception cref="System.ComponentModel.Win32Exception">
    /// The write failed. Any original bytes it replaced were written back, unless the message says otherwise.
    /// </exception>
    /// <remarks>The original bytes are read first, so an address that cannot be read is not written.</remarks>
    RemotePatch Apply(
        RemoteProcess target,
        nint address,
        ReadOnlySpan<byte> replacement,
        string what);
}

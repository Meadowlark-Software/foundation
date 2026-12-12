namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Builds a <see cref="RemoteProcess"/>, supplying the services it needs.</summary>
/// <param name="processId">The target's process id.</param>
/// <param name="writeHandle">The handle opened for writing, or zero for a read-only open.</param>
/// <returns>The process, which owns the write handle and must be disposed.</returns>
/// <remarks>
/// A delegate so <see cref="RemoteProcessOpener"/> does not take services it would only pass on. The registration calls
/// the constructor itself, so a changed constructor fails to compile.
/// </remarks>
internal delegate RemoteProcess CreateRemoteProcess(int processId, nint writeHandle);

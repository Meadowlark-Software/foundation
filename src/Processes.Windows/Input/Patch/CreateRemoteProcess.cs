namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Represents a method that creates a <see cref="RemoteProcess"/> with the services it needs.</summary>
/// <param name="processId">The process ID.</param>
/// <param name="writeHandle">The handle opened for writing, or zero for a process opened for reading.</param>
/// <returns>The process, which owns the write handle and must be disposed.</returns>
/// <remarks>A delegate, so that <see cref="RemoteProcessOpener"/> does not take services it would only pass on.</remarks>
internal delegate RemoteProcess CreateRemoteProcess(int processId, nint writeHandle);

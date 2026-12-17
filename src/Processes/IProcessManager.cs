namespace Meadowlark.Foundation.Processes;

/// <summary>Provides methods that open another process to read its memory and send it input.</summary>
public interface IProcessManager
{
    /// <summary>Opens the process with a name.</summary>
    /// <param name="processName">The process name, with or without <c>.exe</c>.</param>
    /// <returns>The open process.</returns>
    /// <exception cref="InvalidOperationException">
    /// No process has the name, more than one equally plausible process has it, or the process cannot be read.
    /// </exception>
    ITargetProcess Open(string processName);

    /// <summary>Opens the process with an ID.</summary>
    /// <param name="processId">The process ID.</param>
    /// <returns>The open process.</returns>
    /// <exception cref="InvalidOperationException">No process has the ID, or the process cannot be read.</exception>
    /// <remarks>The process must pass the same checks as for <see cref="Open"/>, such as being 64-bit.</remarks>
    ITargetProcess OpenById(int processId);
}

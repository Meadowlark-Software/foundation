namespace Meadowlark.Foundation.Processes;

/// <summary>
/// Opens a target process and answers with the handle, its modules and its reader seam.
/// </summary>
/// <remarks>
/// By name or by id; deriving one from the other would be a second resolution path that could pick a different process.
/// </remarks>
public interface IProcessManager
{
    /// <summary>Opens the process with this name, with or without its <c>.exe</c>.</summary>
    /// <param name="processName">The process name, with or without <c>.exe</c>.</param>
    /// <exception cref="InvalidOperationException">
    /// No such process, more than one equally plausible one, or one this reader cannot work with.
    /// </exception>
    ITargetProcess Open(string processName);

    /// <summary>Opens the process with this id.</summary>
    /// <param name="processId">The target's process id.</param>
    /// <remarks>The same 64-bit, residency and ambiguity checks as <see cref="Open"/> apply.</remarks>
    /// <exception cref="InvalidOperationException">
    /// No process with that id, or one this reader cannot work with.
    /// </exception>
    ITargetProcess OpenById(int processId);
}

namespace Meadowlark.Foundation.Processes;

/// <summary>An open process: its modules, its window and the reader over its memory.</summary>
public interface ITargetProcess : IDisposable
{
    /// <summary>The process this handle is on.</summary>
    int Id { get; }

    /// <summary>What happened when the debug privilege was asked for, for a diagnostic to print.</summary>
    string Privilege { get; }

    /// <summary>The main module, whose version resource names the target's build.</summary>
    LoadedModule Executable { get; }

    /// <summary>Every module loaded in the process, in the loader's order.</summary>
    IReadOnlyList<LoadedModule> Modules { get; }

    /// <summary>
    /// The loaded module an address falls inside, or <c>null</c> when no module owns it.
    /// </summary>
    /// <remarks>Module name plus rva is what survives a restart, so it is what to record.</remarks>
    LoadedModule? ModuleContaining(nint address);

    /// <summary>
    /// Finds a loaded module by name, or refuses and names the ones that are loaded.
    /// </summary>
    /// <exception cref="InvalidOperationException">No module of that name is loaded.</exception>
    /// <remarks>Failing with the loaded module list makes "the offsets are for another build" readable.</remarks>
    LoadedModule RequireModule(string moduleName);

    /// <summary>
    /// Creates the reader for one module, transferring the process handle to it.
    /// </summary>
    /// <param name="module">The module every address will be named against.</param>
    /// <param name="chunkSize">How much of a region one search reads per pass, or <c>null</c> for the reader's default.</param>
    /// <param name="parallelism">How many workers a search divides the regions between, or <c>null</c> for the reader's default.</param>
    /// <exception cref="InvalidOperationException">A reader already exists; there is one handle.</exception>
    /// <remarks>One reader per process: the reader owns the one handle.</remarks>
    IMemoryReader OpenReader(LoadedModule module, int? chunkSize = null, int? parallelism = null);

    /// <summary>Finds the process's main window, or the one whose title the target names.</summary>
    /// <param name="targetWindow">Which of the process's windows to find.</param>
    IWindow FindWindow(WindowTarget targetWindow);
}

namespace Meadowlark.Foundation.Processes;

/// <summary>Provides access to an open process: its modules, its windows, and a reader for its memory.</summary>
public interface ITargetProcess : IDisposable
{
    /// <summary>Gets the process ID.</summary>
    int Id { get; }

    /// <summary>Gets a description of the result of requesting the debug privilege, for a diagnostic.</summary>
    string Privilege { get; }

    /// <summary>Gets the main module, whose version resource names the process's build.</summary>
    LoadedModule Executable { get; }

    /// <summary>Gets every module loaded in the process when it was opened, with the main module first.</summary>
    /// <remarks>
    /// Each module's <see cref="LoadedModule.Build"/> can be read from its file when you first get it. Get it soon after
    /// opening a process whose files can be replaced while it runs.
    /// </remarks>
    IReadOnlyList<LoadedModule> Modules { get; }

    /// <summary>Finds the loaded module that contains an address.</summary>
    /// <param name="address">The address to locate.</param>
    /// <returns>The module that contains <paramref name="address"/>, or <see langword="null"/> if no module does.</returns>
    /// <remarks>Record an address as a module name and offset, which survives a restart.</remarks>
    LoadedModule? ModuleContaining(nint address);

    /// <summary>Finds a loaded module by name.</summary>
    /// <param name="moduleName">The module's file name.</param>
    /// <returns>The module.</returns>
    /// <exception cref="InvalidOperationException">No module of that name is loaded; the message lists the modules that are.</exception>
    LoadedModule RequireModule(string moduleName);

    /// <summary>Creates the process's memory reader and transfers the process handle to it.</summary>
    /// <param name="module">The module that addresses in exception messages are named relative to.</param>
    /// <param name="chunkSize">The number of bytes a search reads at a time, or <see langword="null"/> for the reader's default.</param>
    /// <param name="parallelism">The number of workers a search divides the regions between, or <see langword="null"/> for the reader's default.</param>
    /// <returns>The reader.</returns>
    /// <exception cref="InvalidOperationException">A reader was already created for this process.</exception>
    /// <remarks>A process has one reader, which owns its handle.</remarks>
    IMemoryReader OpenReader(LoadedModule module, int? chunkSize = null, int? parallelism = null);

    /// <summary>Finds the process's main window, or the window whose title contains a fragment.</summary>
    /// <param name="targetWindow">The window to find.</param>
    /// <returns>The window.</returns>
    IWindow FindWindow(WindowTarget targetWindow);
}

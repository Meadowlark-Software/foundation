using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Meadowlark.Foundation.Processes.Windows;

/// <summary>Represents a target process opened for reading: its modules, its build, and a memory reader.</summary>
/// <remarks>
/// The process is opened with <c>PROCESS_QUERY_INFORMATION | PROCESS_VM_READ</c> only, never with write access. The module
/// list is read once, because <c>Process.Modules</c> opens a new handle on every access.
/// </remarks>
internal sealed class WindowsTargetProcess : ITargetProcess
{
    private readonly SafeProcessHandle _handle;
    private readonly IReadOnlyList<LoadedModule> _modules;
    private readonly int _defaultParallelism;
    private WindowsMemoryReader? _reader;
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="WindowsTargetProcess"/> class.</summary>
    /// <param name="handle">The handle to read through.</param>
    /// <param name="id">The process ID.</param>
    /// <param name="privilege">A description of the privilege the handle was opened with, for messages.</param>
    /// <param name="executable">The process's main module.</param>
    /// <param name="modules">The modules loaded in the process.</param>
    /// <param name="defaultParallelism">The number of threads a reader searches with when the caller specifies none.</param>
    public WindowsTargetProcess(
        SafeProcessHandle handle,
        int id,
        string privilege,
        LoadedModule executable,
        IReadOnlyList<LoadedModule> modules,
        int defaultParallelism)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(defaultParallelism);

        _handle = handle;
        _modules = modules;
        _defaultParallelism = defaultParallelism;
        Id = id;
        Privilege = privilege;
        Executable = executable;
    }

    /// <summary>Gets the process ID.</summary>
    public int Id { get; }

    /// <summary>Gets a description of what happened when the debug privilege was requested.</summary>
    public string Privilege { get; }

    /// <summary>Gets the main module, whose version resource is the target's build.</summary>
    public LoadedModule Executable { get; }

    /// <summary>Gets the modules loaded in the process, in the loader's order.</summary>
    public IReadOnlyList<LoadedModule> Modules => _modules;

    /// <inheritdoc />
    public LoadedModule? ModuleContaining(nint address) =>
        _modules.FirstOrDefault(module => module.Image.Contains(address));

    /// <inheritdoc />
    public LoadedModule RequireModule(string moduleName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleName);
        ObjectDisposedException.ThrowIf(_disposed, this);

        var match = _modules.FirstOrDefault(module =>
            string.Equals(module.Image.Module, moduleName, StringComparison.OrdinalIgnoreCase));

        if (match is not null)
        {
            return match;
        }

        var loaded = string.Join(
            ", ",
            _modules.Select(module => module.Image.Module).Order(StringComparer.OrdinalIgnoreCase).Take(24));

        throw new InvalidOperationException(
            $"No module named '{moduleName}' is " +
            $"loaded in '{Executable.Image.Module}'. Loaded: {loaded}. A module-relative address against " +
            "another module is not a stale offset, it is an address of something else.");
    }

    /// <inheritdoc />
    /// <remarks>The handle is a <see cref="SafeProcessHandle"/>, so it is released even if an exception escapes the reader.</remarks>
    public IMemoryReader OpenReader(LoadedModule module, int? chunkSize = null, int? parallelism = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_reader is not null)
        {
            throw new InvalidOperationException(
                "This process already handed its handle to a reader. Reading a second module means opening " +
                "the process again, so each reader owns exactly one handle and neither can close the other's.");
        }

        _reader = new WindowsMemoryReader(
            _handle,
            module.Image,
            chunkSize ?? WindowsMemoryReader.DefaultChunkSize,
            parallelism ?? _defaultParallelism);

        return _reader;
    }

    public IWindow FindWindow(WindowTarget targetWindow)
    {
        uint processId = NativeWindowMethods.GetProcessId(_handle);
        if (processId == 0)
        {
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }

        var matches = new List<(nint Handle, string Title)>();

        NativeWindowMethods.EnumWindows(
            (handle, _) =>
            {
                NativeWindowMethods.GetWindowThreadProcessId(handle, out var windowProcessId);
                if (windowProcessId != processId)
                {
                    return true;
                }

                if (!NativeWindowMethods.IsWindowVisible(handle))
                {
                    return true;
                }

                var title = NativeWindowMethods.GetWindowTitle(handle);
                if (targetWindow.WindowTitleFragment is { Length: > 0 } fragment &&
                    !title.Contains(fragment, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                matches.Add((handle, title));
                return true;
            },
            lParam: 0);

        var windowHandle = matches.Count switch
        {
            1 => matches[0].Handle,
            0 => throw new InvalidOperationException(
                $"No visible window found for process with handle '{_handle}'" +
                (targetWindow.WindowTitleFragment is { Length: > 0 } f ? $" with title containing '{f}'." : ".") +
                " Is the program still starting?"),
            _ => throw new InvalidOperationException(
                $"Found {matches.Count} windows for process with handle '{_handle}': " +
                string.Join(", ", matches.Select(m => $"'{m.Title}'")) +
                ". Set WindowTitleFragment on the WindowTarget to disambiguate."),
        };

        return new Win32Window(windowHandle);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_reader is not null)
        {
            // The reader owns the handle once it exists, and disposing it closes both.
            _reader.Dispose();
        }
        else
        {
            _handle.Dispose();
        }
    }
}

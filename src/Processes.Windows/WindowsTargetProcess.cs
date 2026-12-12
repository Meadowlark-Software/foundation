using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Meadowlark.Foundation.Processes.Windows;

/// <summary>
/// The target process, opened for reading: its modules, its build, and a reader that can do nothing
/// else.
/// </summary>
/// <remarks>
/// <para>
/// Opened with <c>PROCESS_QUERY_INFORMATION | PROCESS_VM_READ</c> (<c>0x0410</c>), never <c>PROCESS_ALL_ACCESS</c>,
/// which grants write access.
/// </para>
/// <para>
/// The module list is read once: <c>Process.MainModule</c> and <c>Process.Modules</c> reopen a handle on every access.
/// Bitness is checked first, since a mismatch surfaces as an unexplained <c>ERROR_PARTIAL_COPY</c>.
/// </para>
/// </remarks>
internal sealed class WindowsTargetProcess : IDisposable, ITargetProcess
{
    private readonly SafeProcessHandle _handle;
    private readonly IReadOnlyList<LoadedModule> _modules;
    private readonly int _defaultParallelism;
    private WindowsMemoryReader? _reader;
    private bool _disposed;

    /// <param name="handle">The handle to read through.</param>
    /// <param name="id">The process id, for messages.</param>
    /// <param name="privilege">Which privilege the handle was opened with, for messages.</param>
    /// <param name="executable">The process's main image.</param>
    /// <param name="modules">The modules resident in it.</param>
    /// <param name="defaultParallelism">
    /// How many workers a reader searches with when the caller names none, derived from the injected processor count.
    /// </param>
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

    /// <summary>The process this handle is on.</summary>
    public int Id { get; }

    /// <summary>What happened when the debug privilege was asked for, for a diagnostic to print.</summary>
    public string Privilege { get; }

    /// <summary>The main module, whose version resource is the target's build label.</summary>
    public LoadedModule Executable { get; }

    /// <summary>Every module loaded in the process, in the loader's order.</summary>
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
    /// <remarks>
    /// The handle is a <see cref="SafeProcessHandle"/>, so an exception unwinding past the reader still releases it.
    /// </remarks>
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

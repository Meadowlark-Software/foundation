using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Meadowlark.Foundation.Platform;
using Microsoft.Win32.SafeHandles;

namespace Meadowlark.Foundation.Processes.Windows;

[SuppressMessage(
    "ApiDesign",
    "RS0030:Do not use banned APIs",
    Justification = "The process seam: the one implementation permitted to find and open a process.")]
internal sealed class WindowsProcessManager : IProcessManager
{
    private readonly IEnvironment _environment;

    public WindowsProcessManager(IEnvironment environment)
    {
        _environment = environment;
    }

    /// <summary>Finds a process by name, opens it for reading, and checks that this reader can read it.</summary>
    /// <param name="processName">The process name, with or without <c>.exe</c>.</param>
    /// <exception cref="InvalidOperationException">
    /// No process has the name, several do and they cannot be told apart, the process is not 64-bit, or a module has no
    /// version resource.
    /// </exception>
    /// <exception cref="Win32Exception">The process cannot be opened, even with the debug privilege.</exception>
    public ITargetProcess Open(string processName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(processName);

        Require64BitHost();

        var name = processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? processName[..^4]
            : processName;

        var running = Process.GetProcessesByName(name);

        try
        {
            if (running.Length == 0)
            {
                throw new InvalidOperationException(
                    $"No process named '{name}' is running, so there is nothing to read.");
            }

            return Target(Select(running, name), name);
        }
        finally
        {
            foreach (var candidate in running)
            {
                candidate.Dispose();
            }
        }
    }

    /// <summary>Opens a process by ID, with the same checks as <see cref="Open"/>.</summary>
    /// <param name="processId">The process ID.</param>
    /// <exception cref="InvalidOperationException">No process has the ID, or this reader cannot read it.</exception>
    /// <exception cref="Win32Exception">The process cannot be opened, even with the debug privilege.</exception>
    public ITargetProcess OpenById(int processId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(processId);

        Require64BitHost();

        Process process;

        try
        {
            process = Process.GetProcessById(processId);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException(
                $"No process with id {processId} is running, so there is nothing to read. A window's owning " +
                "process can exit between the handle being resolved and this call.", exception);
        }

        using (process)
        {
            return Target(process, process.ProcessName);
        }
    }

    /// <summary>Checks that a process is readable, reads its modules, and creates the target.</summary>
    /// <param name="process">The process, which the caller owns and disposes.</param>
    /// <param name="name">The name for a module that has none, and for messages.</param>
    /// <remarks>Bitness is always checked, because a 32-bit target's pointers read as plausible but wrong values.</remarks>
    private WindowsTargetProcess Target(Process process, string name)
    {
        var access = NativeMethods.ProcessQueryInformation | NativeMethods.ProcessVmRead;
        var (handle, privilege) = OpenHandle(process, access);

        try
        {
            if (!NativeMethods.IsWow64Process(handle, out var isWow64))
            {
                throw new Win32Exception(
                    Marshal.GetLastPInvokeError(),
                    $"IsWow64Process failed for '{process.ProcessName}' (pid {process.Id}), so the target's " +
                    "bitness cannot be established and every pointer read would be a guess.");
            }

            if (isWow64)
            {
                throw new InvalidOperationException(
                    $"'{process.ProcessName}' (pid {process.Id}) is a 32-bit process under WOW64, and this " +
                    "reader reads 64-bit pointers. Nothing here would mean anything against it.");
            }

            var modules = ReadModules(process, name);

            if (modules.Count == 0)
            {
                throw new InvalidOperationException(
                    $"'{process.ProcessName}' (pid {process.Id}) reports no loaded modules, so there is no " +
                    "image to read.");
            }

            var executable = modules[0];

            return new WindowsTargetProcess(
                handle,
                process.Id,
                privilege,
                executable,
                modules,
                WindowsMemoryReader.ParallelismFor(_environment.ProcessorCount));
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    /// <summary>Throws if this process is 32-bit, because it cannot read a 64-bit target's pointers.</summary>
    private void Require64BitHost()
    {
        if (!_environment.Is64BitProcess)
        {
            throw new InvalidOperationException(
                $"This process is {IntPtr.Size * 8}-bit, so it cannot read the 64-bit target's pointers. " +
                "Run it as a 64-bit process.");
        }
    }

    /// <summary>Selects the process to read when several share the name.</summary>
    /// <remarks>Only one of them may have a main window; otherwise the name is ambiguous and this method throws.</remarks>
    private static Process Select(Process[] running, string name)
    {
        if (running.Length == 1)
        {
            return running[0];
        }

        var withWindow = running.Where(HasMainWindow).ToList();

        if (withWindow.Count == 1)
        {
            return withWindow[0];
        }

        throw new InvalidOperationException(
            $"Found {running.Length} processes named '{name}', and {withWindow.Count} of them have a main " +
            "window, so which one is the target cannot be decided here. Reading the wrong one would produce a " +
            "plausible reading of something else. Close the others, or use a name only the target has.");
    }

    private static bool HasMainWindow(Process process)
    {
        try
        {
            return process.MainWindowHandle != 0;
        }
        catch (InvalidOperationException)
        {
            // A process that exited between enumeration and inspection has no window and no memory.
            return false;
        }
    }

    /// <summary>Opens a handle, asking for <c>SeDebugPrivilege</c> only if access is denied, and reports whether it did.</summary>
    private static (SafeProcessHandle Handle, string Privilege) OpenHandle(Process process, uint access)
    {
        var (raw, error, privilege) = OpenAskingForPrivilege(
            () =>
            {
                var opened = NativeMethods.OpenProcess(access, false, (uint)process.Id);
                return (opened, opened == 0 ? Marshal.GetLastPInvokeError() : 0);
            },
            ProcessPrivileges.TryEnableDebugPrivilege);

        if (raw == 0)
        {
            throw new Win32Exception(
                error,
                $"OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_VM_READ, pid {process.Id}) failed. " +
                (error == NativeMethods.ErrorAccessDenied
                    ? "Access is denied, which usually means the target is running " +
                      "elevated and this process is not. " + privilege
                    : "The target may have exited, or the handle may be owned by a higher integrity level."));
        }

        return (new SafeProcessHandle(raw, ownsHandle: true), privilege);
    }

    /// <summary>
    /// Opens a process with <paramref name="open"/>, and again if access was denied and <paramref name="enable"/> enabled
    /// the privilege.
    /// </summary>
    /// <remarks>
    /// The error returned is the last <paramref name="open"/>'s, because enabling the privilege replaces the thread's last
    /// error.
    /// </remarks>
    internal static (nint Handle, int Error, string Privilege) OpenAskingForPrivilege(Func<(nint Handle, int Error)> open, EnablePrivilege enable)
    {
        var (handle, error) = open();

        if (handle != 0 || error != NativeMethods.ErrorAccessDenied)
        {
            return (handle, error, "SeDebugPrivilege was not needed.");
        }

        if (enable(out var note))
        {
            (handle, error) = open();
        }

        return (handle, error, note);
    }

    /// <summary>Represents a method that tries to enable a privilege and reports what happened.</summary>
    internal delegate bool EnablePrivilege(out string note);

    /// <summary>Copies the process's module list, reading each module's version resource once.</summary>
    /// <remarks>
    /// No <c>Process</c> handle outlives this method. A module without a version resource has a <see langword="null"/> build.
    /// </remarks>
    private static List<LoadedModule> ReadModules(Process process, string name)
    {
        var modules = new List<LoadedModule>();

        foreach (ProcessModule module in process.Modules)
        {
            var moduleName = string.IsNullOrWhiteSpace(module.ModuleName) ? name + ".exe" : module.ModuleName;

            string? build = null;

            try
            {
                var version = module.FileVersionInfo;
                var value = version.FileVersion ?? version.ProductVersion;

                if (!string.IsNullOrWhiteSpace(value))
                {
                    build = value.Trim();
                }
            }
            catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
            {
                // A module whose version resource cannot be read is still a module with an image base, and
                // the image base is what an rva needs. The failure is not swallowed silently: the null
                // build is what makes the module's line in a report say so.
            }

            modules.Add(new LoadedModule(
                new ModuleImage(moduleName, module.BaseAddress, module.ModuleMemorySize),
                build));
        }

        // The main module first, because it is the one whose version is the target's build label.
        var main = process.MainModule?.ModuleName;

        if (!string.IsNullOrWhiteSpace(main))
        {
            modules.Sort((left, right) => string.Equals(left.Image.Module, main, StringComparison.OrdinalIgnoreCase) ? -1
                : string.Equals(right.Image.Module, main, StringComparison.OrdinalIgnoreCase) ? 1
                : 0);
        }

        return modules;
    }
}

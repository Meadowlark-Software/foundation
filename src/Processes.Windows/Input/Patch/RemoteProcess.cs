using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Represents an open target process whose memory can be read and written and whose exports can be resolved.</summary>
/// <remarks>
/// <para>
/// Exports are resolved by parsing the target's own export directories, following forwarders as <c>GetProcAddress</c>
/// does, up to <see cref="MaxForwarderHops"/>.
/// </para>
/// <para>
/// This class is not thread-safe.
/// </para>
/// </remarks>
public sealed class RemoteProcess : IDisposable
{
    /// <summary>The maximum number of forwarders <see cref="Resolve"/> follows.</summary>
    /// <remarks>A malformed image can contain a cycle of forwarders.</remarks>
    public const int MaxForwarderHops = 4;

    /// <summary>The handle passed to <c>WriteProcessMemory</c>, or zero for a process opened for reading.</summary>
    /// <remarks>Reads go through <see cref="IProcessManager"/>.</remarks>
    private readonly nint _writeHandle;

    private readonly IProcessManager _processes;

    private readonly IPeImageExports _exports;

    private ITargetProcess? _target;

    private IMemoryReader? _reader;

    private bool _disposed;

    internal RemoteProcess(int processId, nint writeHandle, IProcessManager processes, IPeImageExports exports)
    {
        ProcessId = processId;
        _writeHandle = writeHandle;
        _processes = processes;
        _exports = exports;
    }

    /// <summary>Gets the process ID.</summary>
    public int ProcessId { get; }

    /// <summary>Gets the target process, opened on first use.</summary>
    /// <remarks><see cref="IRemoteProcessOpener.Open"/> opens it immediately.</remarks>
    internal ITargetProcess Target
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            return _target ??= _processes.OpenById(ProcessId);
        }
    }

    /// <summary>Gets the reader over the target, opened on first use and owned by <see cref="Target"/>.</summary>
    private IMemoryReader Reader
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            return _reader ??= Target.OpenReader(Target.Executable);
        }
    }

    /// <summary>Gets the ID of the process that owns a window.</summary>
    /// <param name="window">The window handle.</param>
    /// <returns>The ID of the process that owns <paramref name="window"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="window"/> is zero.</exception>
    /// <exception cref="Win32Exception">Windows reports no process for <paramref name="window"/>.</exception>
    public static int ProcessIdOf(nint window)
    {
        if (window == 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(window),
                "A window handle of zero names no window, so it names no process either.");
        }

        var thread = PatchNativeApi.GetWindowThreadProcessId(window, out var processId);

        if (thread == 0 || processId == 0)
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                $"GetWindowThreadProcessId reported no process for window 0x{window:X}.");
        }

        return (int)processId;
    }

    /// <summary>Gets the modules the target has loaded.</summary>
    /// <returns>The modules, in the order Windows reports them, each with its base address in the target.</returns>
    /// <exception cref="ObjectDisposedException">The process is disposed.</exception>
    public IReadOnlyList<RemoteModule> Modules()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return [.. Target.Modules.Select(module => new RemoteModule
        {
            FileName = module.Image.Module,
            BaseAddress = module.Image.BaseAddress,
            ImageSize = (int)module.Image.Size,
        })];
    }

    /// <summary>Finds a loaded module by file name.</summary>
    /// <param name="fileName">The module's file name, with or without <c>.dll</c>, such as <c>user32.dll</c> or <c>user32</c>.</param>
    /// <returns>The module.</returns>
    /// <exception cref="ArgumentException"><paramref name="fileName"/> is <see langword="null"/>, empty, or white space.</exception>
    /// <exception cref="InvalidOperationException">The target has no loaded module named <paramref name="fileName"/>.</exception>
    public RemoteModule Module(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        var wanted = fileName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
            ? fileName
            : fileName + ".dll";

        foreach (var module in Modules())
        {
            if (string.Equals(module.FileName, wanted, StringComparison.OrdinalIgnoreCase))
            {
                return module;
            }
        }

        throw new InvalidOperationException(
            $"Process {ProcessId} has no loaded module named '{wanted}'. A forwarder naming a module that is not " +
            "loaded cannot be followed, and patching the forwarder string's own address would corrupt the export " +
            "table instead of a function.");
    }

    /// <summary>Reads bytes from the target.</summary>
    /// <param name="address">The address in the target to read from.</param>
    /// <param name="count">The number of bytes to read.</param>
    /// <returns>Exactly <paramref name="count"/> bytes.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is zero or negative.</exception>
    /// <exception cref="ObjectDisposedException">The process is disposed.</exception>
    public byte[] Read(nint address, int count)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

        // The reader refuses a short read itself, naming the address and both counts. Addresses are
        // absolute in this process's view of the target, which is what the patch path works in.
        return Reader.ReadBytes(address, count);
    }

    /// <summary>Writes bytes into the target and flushes its instruction cache for the range.</summary>
    /// <param name="address">The address in the target to write to.</param>
    /// <param name="bytes">The bytes to write.</param>
    /// <exception cref="InvalidOperationException">The process was opened for reading only.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="bytes"/> is empty.</exception>
    /// <exception cref="Win32Exception">The write was refused or incomplete, or the cache could not be flushed.</exception>
    /// <exception cref="ObjectDisposedException">The process is disposed.</exception>
    public void Write(nint address, ReadOnlySpan<byte> bytes)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_writeHandle == 0)
        {
            throw new InvalidOperationException(
                $"This target was opened with {nameof(IRemoteProcessOpener.Open)}, which reads and does not write. A caller that " +
                $"means to patch opens it with {nameof(IRemoteProcessOpener.OpenForWrite)}, and the difference is visible at the " +
                "call site rather than in an argument a reader has to follow.");
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bytes.Length, nameof(bytes));

        if (!PatchNativeApi.WriteProcessMemory(_writeHandle, address, bytes, (nuint)bytes.Length, out var written))
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                $"WriteProcessMemory could not write {bytes.Length} byte(s) at 0x{address:X} of process " +
                $"{ProcessId}.");
        }

        if (written != (nuint)bytes.Length)
        {
            throw new Win32Exception(
                $"WriteProcessMemory wrote {written} of {bytes.Length} byte(s) at 0x{address:X} of process " +
                $"{ProcessId}. A short write leaves the target executing a mixture of what it had and what was " +
                "written, which is worse than either.");
        }

        if (!PatchNativeApi.FlushInstructionCache(_writeHandle, address, (nuint)bytes.Length))
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                $"FlushInstructionCache failed for {bytes.Length} byte(s) at 0x{address:X} of process " +
                $"{ProcessId}. The bytes are written but the target may execute what it had already cached, so " +
                "this is refused rather than reported as a success.");
        }
    }

    /// <summary>Resolves an export to its address in the target, following forwarders.</summary>
    /// <param name="module">The module that exports the name.</param>
    /// <param name="exportName">The export's name.</param>
    /// <returns>The export's address and the module that contains it.</returns>
    /// <exception cref="ArgumentException"><paramref name="exportName"/> is <see langword="null"/>, empty, or white space.</exception>
    /// <exception cref="InvalidOperationException">
    /// The module does not export <paramref name="exportName"/>, a forwarder is malformed or names a module that is not
    /// loaded, or the chain is longer than <see cref="MaxForwarderHops"/>.
    /// </exception>
    /// <exception cref="ObjectDisposedException">The process is disposed.</exception>
    public ExportAddress Resolve(RemoteModule module, string exportName)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(exportName);

        var chain = new List<string>();
        var current = module;

        for (var hop = 0; hop <= MaxForwarderHops; hop++)
        {
            var image = Read(current.BaseAddress, current.ImageSize);

            if (!_exports.TryFind(image, exportName, out var target))
            {
                throw new InvalidOperationException(
                    $"{current.FileName} (base 0x{current.BaseAddress:X}, {current.ImageSize} byte(s)) exports no " +
                    $"'{exportName}'. An export that is not there cannot be patched, and a build that renamed or " +
                    "removed it must be refused rather than guessed at.");
            }

            if (!target.IsForwarder)
            {
                return new ExportAddress
                {
                    Name = exportName,
                    Module = current,
                    Address = current.AddressOf(target.Rva),
                    ForwardedThrough = chain,
                };
            }

            var forwarder = target.Forwarder!; // IsForwarder, checked above, means it is set.
            var separator = forwarder.IndexOf('.', StringComparison.Ordinal);

            if (separator <= 0 || separator == forwarder.Length - 1)
            {
                throw new InvalidOperationException(
                    $"{current.FileName}'s '{exportName}' forwards to '{forwarder}', which is not " +
                    "MODULE.Function. The chain cannot be followed, and the address of the string itself is not " +
                    "a function to patch.");
            }

            chain.Add($"{current.FileName}!{exportName} -> {forwarder}");

            current = Module(forwarder[..separator]);
            exportName = forwarder[(separator + 1)..];
        }

        throw new InvalidOperationException(
            $"Following '{module.FileName}'s export through more than {MaxForwarderHops} forwarder hops did not " +
            $"reach a function: {string.Join(", ", chain)}. A chain that long is a cycle or a malformed image.");
    }

    /// <summary>Closes the process's handles.</summary>
    /// <remarks>Calls after the first do nothing.</remarks>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        // The reader shares the target's handle, so disposing the target releases both; only the write path's
        // separate handle needs closing here, and only when it was opened.
        _target?.Dispose();

        if (_writeHandle != 0)
        {
            PatchNativeApi.CloseHandle(_writeHandle);
        }
    }
}

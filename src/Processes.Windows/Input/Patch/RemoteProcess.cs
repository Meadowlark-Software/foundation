using System.ComponentModel;
using System.Runtime.InteropServices;
using Meadowlark.Foundation.Processes;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>
/// A handle on a target process that can read its bytes, walk its modules and resolve its exports.
/// </summary>
/// <remarks>
/// <para>
/// An <c>HMODULE</c> is meaningful only in its own process, so this replaces <c>GetProcAddress</c> by enumerating the
/// target's modules and parsing its export directory with <see cref="PeImageExports"/>.
/// </para>
/// <para>
/// Images are read whole so bounds checks use the real length. Forwarders are followed, as <c>GetProcAddress</c> does,
/// bounded by <see cref="MaxForwarderHops"/>; patching a forwarder entry would overwrite the export table.
/// </para>
/// <para>
/// Not thread-safe.
/// </para>
/// </remarks>
public sealed class RemoteProcess : IDisposable
{
    /// <summary>How many forwarder hops are followed before the chain is declared a loop or a mistake.</summary>
    /// <remarks>
    /// Finite because a malformed or hostile image can name a cycle, which without a bound would spin forever
    /// inside a diagnostic that is supposed to fail loudly.
    /// </remarks>
    public const int MaxForwarderHops = 4;

    /// <summary>The write path's own handle, or zero for a read-only open.</summary>
    /// <remarks>
    /// Reads go through <see cref="IProcessManager"/>; this is the one handle that may pass to <c>WriteProcessMemory</c>, and a
    /// read-only open has none.
    /// </remarks>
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

    /// <summary>The target's process id.</summary>
    public int ProcessId { get; }

    /// <summary>
    /// The reader's handle on the target, opened on first use.
    /// </summary>
    /// <remarks>
    /// Lazy only after <see cref="IRemoteProcessOpener.OpenForWrite"/>; <see cref="IRemoteProcessOpener.Open"/> resolves it
    /// during construction.
    /// </remarks>
    internal ITargetProcess Target
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            return _target ??= _processes.OpenById(ProcessId);
        }
    }

    /// <summary>The reader over the target, opened once and owned by <see cref="Target"/>.</summary>
    private IMemoryReader Reader
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            return _reader ??= Target.OpenReader(Target.Executable);
        }
    }

    /// <summary>Resolves the process that owns a window, which is how every other verb names its target.</summary>
    /// <param name="window">The target's window handle.</param>
    /// <returns>The owning process id.</returns>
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

    /// <summary>Every module the target has loaded, in the order the snapshot reports them.</summary>
    /// <returns>The modules, each with the base address it has <i>in the target</i>.</returns>
    /// <remarks>
    /// The snapshot and its retry against a changing module list belong to <see cref="ITargetProcess"/>; this maps what it
    /// returns into the shape the patch path reads.
    /// </remarks>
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

    /// <summary>Finds a loaded module by file name, with or without its extension.</summary>
    /// <param name="fileName">Such as <c>user32.dll</c>, or <c>user32</c>.</param>
    /// <returns>The module.</returns>
    /// <remarks>A forwarder spells its module without an extension (<c>WIN32U.NtUserGetCursorPos</c>).</remarks>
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

    /// <summary>Reads bytes out of the target.</summary>
    /// <param name="address">An address in the target.</param>
    /// <param name="count">How many bytes to read.</param>
    /// <returns>Exactly <paramref name="count"/> bytes.</returns>
    public byte[] Read(nint address, int count)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count, nameof(count));

        // The reader refuses a short read itself, naming the address and both counts. Addresses are
        // absolute in this process's view of the target, which is what the patch path works in.
        return Reader.ReadBytes(address, count);
    }

    /// <summary>Writes bytes into the target, then discards its cached instructions for the range.</summary>
    /// <param name="address">An address in the target.</param>
    /// <param name="bytes">The bytes to write.</param>
    /// <remarks>
    /// The instruction-cache flush is part of the write, since every write here is code. Protection is left to
    /// <c>WriteProcessMemory</c>. A short write is refused.
    /// </remarks>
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

    /// <summary>Resolves an export to the address a patch would be written to, following forwarders.</summary>
    /// <param name="module">The module to look the export up in.</param>
    /// <param name="exportName">The export's name.</param>
    /// <returns>The address, and which module it turned out to be in.</returns>
    /// <exception cref="InvalidOperationException">
    /// The module does not export that name, or the forwarder chain names a module that is not loaded, or it is
    /// longer than <see cref="MaxForwarderHops"/>.
    /// </exception>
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

    /// <summary>Closes the handle. Safe to call more than once.</summary>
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

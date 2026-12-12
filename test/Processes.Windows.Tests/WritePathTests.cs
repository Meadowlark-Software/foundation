using System.Reflection;
using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows.Tests;

/// <summary>Holds the line between reading a process and changing it, over the native functions the package declares.</summary>
/// <remarks>Code can change another process only through a native function, so the declarations are all there is to check.</remarks>
public sealed class WritePathTests
{
    private const string InputNamespace = "Meadowlark.Foundation.Processes.Windows.Input";

    /// <summary>Functions that change a process or send it something, without the A or W an export may end in.</summary>
    private static readonly string[] Changing =
    [
        "WriteProcessMemory", "NtWriteVirtualMemory", "VirtualProtectEx", "VirtualAllocEx", "VirtualFreeEx",
        "CreateRemoteThread", "CreateRemoteThreadEx", "QueueUserAPC", "SetThreadContext", "SetWindowsHookEx",
        "SuspendThread", "ResumeThread", "PostMessage", "SendMessage", "SendMessageTimeout", "SendInput", "SetCursorPos",
    ];

    [Fact]
    public void OnlyInputDeclaresAFunctionThatChangesAnotherProcess() =>
        Assert.DoesNotContain(Imports(), import => IsChanging(import) && !IsInput(import));

    [Fact]
    public void OnlyThePatchFolderDeclaresAFunctionThatWritesMemory()
    {
        // Also the check that the scan sees the declarations at all: one that found none would pass the test above.
        var writer = Assert.Single(Imports(), import => import.Function == "WriteProcessMemory");

        Assert.Equal($"{InputNamespace}.Patch", writer.Type.Namespace);
    }

    private static bool IsChanging((Type Type, string Function) import) =>
        Changing.Contains(import.Function, StringComparer.OrdinalIgnoreCase)
        || Changing.Contains(import.Function[..^1], StringComparer.OrdinalIgnoreCase);

    private static bool IsInput((Type Type, string Function) import) =>
        import.Type.Namespace is { } name
        && (name == InputNamespace || name.StartsWith(InputNamespace + ".", StringComparison.Ordinal));

    private static IEnumerable<(Type Type, string Function)> Imports() =>
        from type in typeof(WindowsProcessManager).Assembly.GetTypes()
        from method in type.GetMethods(
            BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
        let import = method.GetCustomAttribute<DllImportAttribute>()
        where import is not null
        select (type, import.EntryPoint ?? method.Name);
}

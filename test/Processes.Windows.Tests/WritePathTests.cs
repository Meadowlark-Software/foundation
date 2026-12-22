using System.Reflection;
using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows.Tests;

/// <summary>Tests that only input code declares native functions that can change another process.</summary>
/// <remarks>Code can change another process only through a native function, so checking the declarations is enough.</remarks>
public sealed class WritePathTests
{
    private const string InputNamespace = "Meadowlark.Foundation.Processes.Windows.Input";

    /// <summary>The functions that change a process or send it something, without the A or W suffix an export may have.</summary>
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
        // This also checks that the scan finds declarations; if it found none, the test above would pass.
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

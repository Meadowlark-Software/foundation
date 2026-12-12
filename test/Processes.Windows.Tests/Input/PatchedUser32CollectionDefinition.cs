namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>The collection the tests that patch this process's own <c>user32</c> belong to, which runs them alone.</summary>
/// <remarks>
/// These tests write a stub over an export's head in the test host's own image, a process-wide resource; run beside
/// each other, one fails on another's "already patched" guard.
/// </remarks>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PatchedUser32CollectionDefinition
{
    /// <summary>The collection's name, as the tests that belong to it spell it.</summary>
    public const string Name = "patched-user32";
}

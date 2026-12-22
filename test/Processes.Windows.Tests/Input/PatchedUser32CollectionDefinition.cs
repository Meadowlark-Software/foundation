namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Defines the collection of tests that patch this process's own <c>user32</c>, which runs without parallel tests.</summary>
/// <remarks>
/// The patched image is shared by the whole process, so if these tests ran in parallel, one would fail because another had
/// already patched an export.
/// </remarks>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PatchedUser32CollectionDefinition
{
    /// <summary>The collection's name.</summary>
    public const string Name = "patched-user32";
}

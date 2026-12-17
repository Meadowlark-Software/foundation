namespace Meadowlark.Foundation.Architecture;

/// <summary>Represents what an architecture check inspected and the violations it found.</summary>
/// <remarks>
/// A check that inspects nothing proves nothing, such as after a rename, so <see cref="Passed"/> requires
/// <see cref="Inspected"/> to be non-empty as well as <see cref="Violations"/> to be empty.
/// </remarks>
public sealed record CheckResult
{
    /// <summary>Gets the check's name.</summary>
    public required string Check { get; init; }

    /// <summary>Gets the names of the types, projects, or files the check inspected.</summary>
    public required IReadOnlyList<string> Inspected { get; init; }

    /// <summary>Gets the violations of the rule, including known exceptions that no longer apply.</summary>
    public required IReadOnlyList<Violation> Violations { get; init; }

    /// <summary>Gets a value indicating whether the check inspected something and found no violations.</summary>
    public bool Passed => Inspected.Count > 0 && Violations.Count == 0;
}

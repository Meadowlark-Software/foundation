namespace Meadowlark.Foundation.Architecture;

/// <summary>What a check inspected and what it found.</summary>
/// <remarks>
/// A check that inspected nothing proves nothing: a rename can make it pass vacuously, so callers assert that
/// <see cref="Inspected"/> is not empty as well as that <see cref="Violations"/> is.
/// </remarks>
public sealed record CheckResult
{
    /// <summary>The check's name.</summary>
    public required string Check { get; init; }

    /// <summary>What the check looked at: type names, project names or file paths.</summary>
    public required IReadOnlyList<string> Inspected { get; init; }

    /// <summary>Each breach of the rule, including exceptions that no longer apply.</summary>
    public required IReadOnlyList<Violation> Violations { get; init; }

    /// <summary>Whether the check inspected something and found nothing wrong.</summary>
    public bool Passed => Inspected.Count > 0 && Violations.Count == 0;
}

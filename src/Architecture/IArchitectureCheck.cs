namespace Meadowlark.Foundation.Architecture;

/// <summary>A check of a codebase against one rule.</summary>
public interface IArchitectureCheck
{
    /// <summary>A short name for the rule the check enforces, used in failure messages.</summary>
    string Name { get; }

    /// <summary>Runs the check.</summary>
    Task<CheckResult> RunAsync(CancellationToken cancellationToken);
}

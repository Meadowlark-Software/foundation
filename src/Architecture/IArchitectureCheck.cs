namespace Meadowlark.Foundation.Architecture;

/// <summary>Defines a check of a codebase against one architecture rule.</summary>
public interface IArchitectureCheck
{
    /// <summary>Gets a short name for the rule, used in failure messages.</summary>
    string Name { get; }

    /// <summary>Runs the check.</summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is what the check inspected and found.</returns>
    Task<CheckResult> RunAsync(CancellationToken cancellationToken);
}

using Xunit;

namespace Meadowlark.Foundation.Architecture.Xunit;

// Static, like xUnit's own Assert, so tests read the same way.

/// <summary>Provides xUnit assertions for architecture checks.</summary>
public static class ArchitectureAssert
{
    /// <summary>Runs a check and fails the test if it inspected nothing or found any violation.</summary>
    /// <param name="check">The check to run.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>The failure message lists every violation.</remarks>
    public static async Task PassesAsync(IArchitectureCheck check, CancellationToken cancellationToken)
    {
        var result = await check.RunAsync(cancellationToken).ConfigureAwait(false);
        if (result.Inspected.Count == 0)
        {
            Assert.Fail($"{result.Check}: inspected nothing, so it proves nothing. Check its inputs: paths, types or the table heading.");
        }

        if (result.Violations.Count > 0)
        {
            var lines = string.Join(Environment.NewLine, result.Violations.Select(violation => "  " + violation));
            Assert.Fail(
                $"{result.Check}: {result.Violations.Count} violation(s) among {result.Inspected.Count} inspected:{Environment.NewLine}{lines}");
        }
    }
}

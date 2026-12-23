namespace Meadowlark.Foundation.Architecture;

// Static because it holds only an assertion, as an assertion library does.

/// <summary>Provides an assertion for architecture checks, for use with any test framework.</summary>
public static class ArchitectureAssert
{
    /// <summary>Runs a check and throws an exception if it inspected nothing or found any violation.</summary>
    /// <param name="check">The check to run.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="ArchitectureCheckFailedException">
    /// The check inspected nothing or found a violation. The message lists every violation.
    /// </exception>
    public static async Task PassesAsync(IArchitectureCheck check, CancellationToken cancellationToken)
    {
        var result = await check.RunAsync(cancellationToken).ConfigureAwait(false);
        if (!result.Passed)
        {
            throw new ArchitectureCheckFailedException(result);
        }
    }
}

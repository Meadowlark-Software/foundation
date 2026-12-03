using Xunit;

namespace Meadowlark.Foundation.Architecture.Xunit;

/// <summary>Assertions for architecture checks.</summary>
/// <remarks>Static, like xUnit's own <c>Assert</c>, so tests read the same way.</remarks>
public static class ArchitectureAssert
{
    /// <summary>Runs a check and fails if it inspected nothing or found any violation, listing each one.</summary>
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

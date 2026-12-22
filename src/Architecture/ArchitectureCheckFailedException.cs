namespace Meadowlark.Foundation.Architecture;

/// <summary>
/// Represents the exception that <see cref="ArchitectureAssert"/> throws when a check inspected nothing or found a
/// violation.
/// </summary>
public sealed class ArchitectureCheckFailedException : Exception
{
    internal ArchitectureCheckFailedException(CheckResult result)
        : base(Describe(result))
    {
        Result = result;
    }

    /// <summary>Gets what the check inspected and the violations it found.</summary>
    public CheckResult Result { get; }

    private static string Describe(CheckResult result)
    {
        if (result.Inspected.Count == 0 && result.Violations.Count == 0)
        {
            return $"{result.Check}: the check inspected nothing. Check its inputs, such as the paths, types, or table heading.";
        }

        var lines = string.Join(Environment.NewLine, result.Violations.Select(violation => "  " + violation));
        return $"{result.Check}: {result.Violations.Count} violation(s) among {result.Inspected.Count} inspected:{Environment.NewLine}{lines}";
    }
}

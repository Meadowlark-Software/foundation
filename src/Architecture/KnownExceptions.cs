namespace Meadowlark.Foundation.Architecture;

/// <summary>Provides a method that applies a check's list of known exceptions.</summary>
internal static class KnownExceptions
{
    /// <summary>Removes violations whose subject is a known exception, and reports each exception that matches no violation.</summary>
    public static IReadOnlyList<Violation> Apply(IEnumerable<Violation> violations, IReadOnlyCollection<string> exceptions)
    {
        var all = violations.ToList();
        var kept = all.Where(violation => !exceptions.Contains(violation.Subject, StringComparer.Ordinal));
        var stale = exceptions
            .Where(exception => !all.Any(violation => string.Equals(violation.Subject, exception, StringComparison.Ordinal)))
            .Select(exception => Violation.Of(exception, "is listed as an exception but no longer breaks the rule; remove it from the list"));
        return [.. kept, .. stale];
    }
}

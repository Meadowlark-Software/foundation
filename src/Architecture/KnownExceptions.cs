namespace Meadowlark.Foundation.Architecture;

/// <summary>Applies a check's list of known exceptions, which may only shrink.</summary>
internal static class KnownExceptions
{
    /// <summary>
    /// Drops violations whose subject is a known exception, and reports each exception that matched nothing, so a fixed
    /// exception has to be removed from the list.
    /// </summary>
    public static IReadOnlyList<Violation> Apply(IEnumerable<Violation> violations, IReadOnlyCollection<string> exceptions)
    {
        var all = violations.ToList();
        var kept = all.Where(violation => !exceptions.Contains(violation.Subject, StringComparer.Ordinal));
        var stale = exceptions
            .Where(exception => !all.Any(violation => string.Equals(violation.Subject, exception, StringComparison.Ordinal)))
            .Select(exception => new Violation
            {
                Subject = exception,
                Location = exception,
                Message = "is listed as an exception but no longer breaks the rule; remove it from the list",
            });
        return [.. kept, .. stale];
    }
}

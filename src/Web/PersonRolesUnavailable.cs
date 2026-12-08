namespace Meadowlark.Foundation.Web;

/// <summary>
/// A request's mark that <see cref="IPersonRoles"/> could not find out its person's roles, kept as a feature of the
/// request, so authorization and the session answer 503 rather than as if the person had none.
/// </summary>
/// <param name="RetryAfter">What <see cref="PersonRolesUnavailableException.RetryAfter"/> said, if anything.</param>
internal sealed record PersonRolesUnavailable(TimeSpan? RetryAfter);

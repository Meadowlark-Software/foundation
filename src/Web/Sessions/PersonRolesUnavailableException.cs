namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// Thrown by an <see cref="IPersonRoles"/> that cannot find out a person's roles for now, such as when the worker that
/// owns them does not answer: the package then answers every request whose endpoint needs someone signed in 503, as a
/// problem whose code is <see cref="ProblemCode"/>, before authorization decides, rather than letting it go on without
/// the roles.
/// </summary>
/// <remarks>
/// An exception, not a value, so a service whose roles are always known changes nothing; a roles source that cannot be
/// reached is broken infrastructure, which the package turns into the answer. Failing every such request, not only those
/// that need a role, keeps closed a check that refuses a person for a role they have, such as <c>suspended</c>. An
/// endpoint that allows anonymous requests never asks for the roles, so it still answers.
/// </remarks>
public sealed class PersonRolesUnavailableException : Exception
{
    /// <summary>The code of the 503 problem answered while the roles are unknown, for the client to say "try again".</summary>
    public const string ProblemCode = "rolesUnavailable";

    private readonly TimeSpan? _retryAfter;

    /// <summary>Says the roles could not be found out, with no more said.</summary>
    public PersonRolesUnavailableException()
        : base("The person's roles could not be found out for now.")
    {
    }

    /// <summary>Says the roles could not be found out, and why, such as which source did not answer.</summary>
    public PersonRolesUnavailableException(string message)
        : base(message)
    {
    }

    /// <summary>Says the roles could not be found out, and why, with the failure that stopped the lookup.</summary>
    public PersonRolesUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    /// How long the client should wait before asking again, sent as the answer's <c>Retry-After</c> header in whole
    /// seconds, rounded up, and as the problem's <c>retryAfterSeconds</c>, at most a day; null, unless set, sends neither.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The time is not above zero.</exception>
    public TimeSpan? RetryAfter
    {
        get => _retryAfter;
        init
        {
            if (value is { } wait)
            {
                ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(wait, TimeSpan.Zero, nameof(RetryAfter));
            }

            _retryAfter = value;
        }
    }
}

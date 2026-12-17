namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// The exception that is thrown by an <see cref="IPersonRoles"/> when a person's roles are temporarily unavailable, such
/// as when the worker that owns them does not respond.
/// </summary>
/// <remarks>
/// Every request to an endpoint that needs a signed-in person is then answered 503, as a problem whose code is
/// <see cref="ProblemCode"/>, before authorization runs. Failing every such request, not only those that need a role,
/// keeps a check that refuses a role, such as <c>suspended</c>, closed. Endpoints that allow anonymous requests still
/// respond.
/// </remarks>
public sealed class PersonRolesUnavailableException : Exception
{
    /// <summary>The problem code of the 503 response while the roles are unavailable.</summary>
    public const string ProblemCode = "rolesUnavailable";

    private readonly TimeSpan? _retryAfter;

    /// <summary>Initializes a new instance of the <see cref="PersonRolesUnavailableException"/> class.</summary>
    public PersonRolesUnavailableException()
        : base("The person's roles could not be found out for now.")
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PersonRolesUnavailableException"/> class with a specified error message.
    /// </summary>
    /// <param name="message">The message that describes the error, such as which source did not respond.</param>
    public PersonRolesUnavailableException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PersonRolesUnavailableException"/> class with a specified error message
    /// and the exception that is the cause of this exception.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    public PersonRolesUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    /// Gets how long the client should wait before retrying. The default is <see langword="null"/>, which sends no wait.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is zero or negative.</exception>
    /// <remarks>
    /// The wait is sent as the <c>Retry-After</c> header and the problem's <c>retryAfterSeconds</c>, in whole seconds rounded
    /// up, capped at one day.
    /// </remarks>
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

using Meadowlark.Foundation.Web.Sessions;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// The exception that is thrown when a dependency the response needs is temporarily unavailable, such as a worker or
/// another service that does not respond.
/// </summary>
/// <remarks>
/// The request is answered 503 as a problem whose code is <see cref="Code"/>, with a <c>Retry-After</c> header and the
/// problem's <c>retryAfterSeconds</c> when <see cref="RetryAfter"/> is set. This applies to minimal endpoints and
/// controllers. If the response has already started, the request fails instead. Each 503 is logged as a warning that
/// names the route. Exceptions of other types listed in <see cref="WebDefaults.ServiceUnavailableExceptions"/> are
/// answered 503 too, and an <see cref="IPersonRoles"/> throws <see cref="PersonRolesUnavailableException"/> instead.
/// </remarks>
public sealed class ServiceUnavailableException : Exception
{
    /// <summary>The default problem code of the 503 response.</summary>
    public const string ProblemCode = "serviceUnavailable";

    private readonly string _code = ProblemCode;
    private readonly TimeSpan? _retryAfter;

    /// <summary>Initializes a new instance of the <see cref="ServiceUnavailableException"/> class.</summary>
    public ServiceUnavailableException()
        : base("A dependency is temporarily unavailable.")
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ServiceUnavailableException"/> class with a specified error message.</summary>
    /// <param name="message">The message that describes the error, such as which service did not respond.</param>
    public ServiceUnavailableException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ServiceUnavailableException"/> class with a specified error message and
    /// the exception that is the cause of this exception.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    public ServiceUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Gets the problem's code, such as <c>pricesUnavailable</c>. The default is <see cref="ProblemCode"/>.</summary>
    /// <exception cref="ArgumentException">The value is empty or white space.</exception>
    public string Code
    {
        get => _code;
        init
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value, nameof(Code));
            _code = value;
        }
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

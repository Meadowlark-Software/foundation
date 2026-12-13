using Meadowlark.Foundation.Web.Sessions;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Thrown when what an answer needs cannot be had for now, such as when a worker or another service the API asks does
/// not answer: the package answers the request 503, as a problem whose code is <see cref="Code"/>, with
/// <c>Retry-After</c> and the problem's <c>retryAfterSeconds</c> when <see cref="RetryAfter"/> is set, rather than a 500.
/// An exception thrown by something else, such as a message bus's timeout, is answered the same way when its type is in
/// <see cref="WebDefaults.ServiceUnavailableExceptions"/>.
/// </summary>
/// <remarks>
/// An exception, not a value, because a backend that cannot be reached is broken infrastructure, which the package turns
/// into the answer wherever it is thrown, a minimal endpoint or a controller; an <see cref="IPersonRoles"/> throws
/// <see cref="PersonRolesUnavailableException"/>, which is answered the same way. The answer is written by the problem
/// answers of <c>UseProblemAnswers</c>; an answer that has already started is left to fail.
/// </remarks>
public sealed class ServiceUnavailableException : Exception
{
    /// <summary>The code of the 503 problem unless <see cref="Code"/> says another, for the client to say "try again".</summary>
    public const string ProblemCode = "serviceUnavailable";

    private readonly string _code = ProblemCode;
    private readonly TimeSpan? _retryAfter;

    /// <summary>Says what the answer needs cannot be had for now, with no more said.</summary>
    public ServiceUnavailableException()
        : base("What the answer needs cannot be had for now.")
    {
    }

    /// <summary>Says what the answer needs cannot be had for now, and why, such as which service did not answer.</summary>
    public ServiceUnavailableException(string message)
        : base(message)
    {
    }

    /// <summary>Says what the answer needs cannot be had for now, and why, with the failure that stopped it.</summary>
    public ServiceUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    /// The problem's code, such as <c>pricesUnavailable</c>, for the client to branch on; <see cref="ProblemCode"/> unless
    /// set.
    /// </summary>
    /// <exception cref="ArgumentException">The code is empty or white space.</exception>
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

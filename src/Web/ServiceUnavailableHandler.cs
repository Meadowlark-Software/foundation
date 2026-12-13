using System.Globalization;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Answers a <see cref="ServiceUnavailableException"/>, a <see cref="PersonRolesUnavailableException"/>, or an exception whose type
/// <see cref="WebDefaults.ServiceUnavailableExceptions"/> lists, 503, as a problem with the exception's code, and
/// <c>Retry-After</c> when it gave one, and logs a warning, since ASP.NET logs nothing for an exception a handler answers.
/// </summary>
/// <remarks>
/// A <see cref="PersonRolesUnavailableException"/> comes from authentication, before authorization decides, so no
/// request that needs someone signed in goes on without the roles: a check that refuses a person for a role they have,
/// such as <c>suspended</c>, would otherwise let them in while the roles are unknown.
/// </remarks>
internal sealed class ServiceUnavailableHandler : IExceptionHandler
{
    /// <summary>The longest wait said, a day, so a mistaken one does not overflow the header.</summary>
    internal static readonly TimeSpan LongestRetryAfter = TimeSpan.FromDays(1);

    private readonly IProblemDetailsService _problems;
    private readonly ServiceUnavailableOptions _options;
    private readonly ILogger<ServiceUnavailableHandler> _logger;

    public ServiceUnavailableHandler(IProblemDetailsService problems, IOptions<ServiceUnavailableOptions> options, ILogger<ServiceUnavailableHandler> logger)
    {
        _problems = problems;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>
    /// Registers the handler once, however many of <c>AddWebDefaults</c> and <c>AddPersonRoles</c> ask for it, since
    /// <c>AddExceptionHandler</c> adds one each time it is called.
    /// </summary>
    internal static void AddTo(IServiceCollection services) =>
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IExceptionHandler, ServiceUnavailableHandler>());

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        (string Code, TimeSpan? RetryAfter)? unavailable = exception switch
        {
            ServiceUnavailableException service => (service.Code, service.RetryAfter),
            PersonRolesUnavailableException roles => (PersonRolesUnavailableException.ProblemCode, roles.RetryAfter),
            _ when _options.ExceptionTypes.Any(type => type.IsInstanceOfType(exception)) => (ServiceUnavailableException.ProblemCode, null),
            _ => null,
        };
        if (unavailable is not { } answer || httpContext.Response.HasStarted)
        {
            return false;
        }

        WebLog.ServiceUnavailable(_logger, httpContext.Request.Method, httpContext.Request.Path.ToString(), exception);
        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status503ServiceUnavailable,
            Extensions = { [Problems.CodeMember] = answer.Code },
        };

        if (answer.RetryAfter is { } retryAfter)
        {
            var seconds = (int)Math.Ceiling((retryAfter < LongestRetryAfter ? retryAfter : LongestRetryAfter).TotalSeconds);
            httpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
            problem.Extensions[Problems.RetryAfterSecondsMember] = seconds;
        }

        return await _problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem, Exception = exception })
            .ConfigureAwait(false);
    }
}

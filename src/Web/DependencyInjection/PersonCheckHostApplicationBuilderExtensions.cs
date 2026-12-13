using Meadowlark.Foundation.Web.Sessions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Web.DependencyInjection;

/// <summary>Registers what decides whether a signed-in person may keep their session.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class PersonCheckHostApplicationBuilderExtensions
{
    /// <summary>
    /// Asks <typeparamref name="TCheck"/>, from each request's scope, whether the person a session holds may keep it,
    /// for a request routed to an endpoint that does not allow anonymous requests, after the session's own limits and
    /// sign-outs. A session it refuses ends, and the request is answered as if no one had signed in. When it throws a
    /// <see cref="ServiceUnavailableException"/>, the request is answered 503 and the session kept. It needs
    /// <c>AddCookieSignIn</c>, before or after this call.
    /// </summary>
    /// <remarks>
    /// The 503 is written by an <c>IExceptionHandler</c> it registers, which the problem answers of
    /// <c>UseProblemAnswers</c> run; without them, the request fails with the exception, which still lets no one in.
    /// </remarks>
    /// <exception cref="InvalidOperationException">It was called before, with this check or another.</exception>
    public static IHostApplicationBuilder AddPersonCheck<TCheck>(this IHostApplicationBuilder builder)
        where TCheck : class, IPersonCheck
    {
        if (builder.Services.Any(descriptor => descriptor.ServiceType == typeof(IPersonCheck)))
        {
            throw new InvalidOperationException("AddPersonCheck was called twice; whether a person keeps a session is decided in one place.");
        }

        builder.Services.AddScoped<IPersonCheck, TCheck>();
        ServiceUnavailableHandler.AddTo(builder.Services);
        return builder;
    }
}

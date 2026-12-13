using Meadowlark.Foundation.Web.Sessions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Web.DependencyInjection;

/// <summary>Registers what the session's answer tells the client beyond the person's name and roles.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class SessionDetailsHostApplicationBuilderExtensions
{
    /// <summary>
    /// Has the session's GET, and a sign-in by name in development, answer <c>details</c> beside the name and roles: what
    /// <typeparamref name="TDetails"/>, asked from the request's scope, says of the person, such as the service's own id
    /// for them, so the client learns it with the session rather than by asking again. A
    /// <see cref="ServiceUnavailableException"/> from it is answered 503.
    /// </summary>
    /// <exception cref="InvalidOperationException">It was called before, with these details or others.</exception>
    public static IHostApplicationBuilder AddSessionDetails<TDetails>(this IHostApplicationBuilder builder)
        where TDetails : class, ISessionDetails
    {
        if (builder.Services.Any(descriptor => descriptor.ServiceType == typeof(ISessionDetails)))
        {
            throw new InvalidOperationException("AddSessionDetails was called twice; the session's details come from one place.");
        }

        builder.Services.AddScoped<ISessionDetails, TDetails>();
        ServiceUnavailableHandler.AddTo(builder.Services);
        return builder;
    }
}

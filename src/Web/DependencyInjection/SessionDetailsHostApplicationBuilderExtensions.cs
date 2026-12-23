using System.Diagnostics.CodeAnalysis;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Web.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register the session's details beyond the person's name and roles.</summary>
public static class SessionDetailsHostApplicationBuilderExtensions
{
    /// <summary>
    /// Registers <typeparamref name="TDetails"/> to supply the <c>details</c> that the session's GET, and the development
    /// sign-in by name, return beside the name and roles.
    /// </summary>
    /// <typeparam name="TDetails">The type of the details source, resolved from the request's scope.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException">An <see cref="ISessionDetails"/> is already registered.</exception>
    /// <remarks>A <see cref="ServiceUnavailableException"/> from <typeparamref name="TDetails"/> is answered 503.</remarks>
    public static IHostApplicationBuilder AddSessionDetails<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TDetails>(this IHostApplicationBuilder builder)
        where TDetails : class, ISessionDetails
    {
        if (builder.Services.Any(descriptor => descriptor.ServiceType == typeof(ISessionDetails)))
        {
            throw new InvalidOperationException("An ISessionDetails is already registered. Call AddSessionDetails only once.");
        }

        builder.Services.AddScoped<ISessionDetails, TDetails>();
        ServiceUnavailableHandler.AddTo(builder.Services);
        return builder;
    }
}

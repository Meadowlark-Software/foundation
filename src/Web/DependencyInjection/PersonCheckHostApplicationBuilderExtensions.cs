using System.Diagnostics.CodeAnalysis;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Web.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register the check of whether a signed-in person may keep their session.</summary>
public static class PersonCheckHostApplicationBuilderExtensions
{
    /// <summary>Registers <typeparamref name="TCheck"/> to decide whether a signed-in person may keep their session.</summary>
    /// <typeparam name="TCheck">The type of the check, resolved from each request's scope.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException">An <see cref="IPersonCheck"/> is already registered.</exception>
    /// <remarks>
    /// <para>
    /// The check runs for a request routed to an endpoint that does not allow anonymous requests, after the session's age
    /// limit and sign-outs. A refused session ends, and the request is answered as if no one had signed in. When the
    /// check throws a <see cref="ServiceUnavailableException"/>, the request is answered 503 and the session kept. It
    /// requires <c>AddCookieSignIn</c>, before or after this call.
    /// </para>
    /// <para>
    /// The 503 is written by an <c>IExceptionHandler</c> that <c>UseProblemAnswers</c> runs; without it, the request fails
    /// with the exception, which still lets no one in.
    /// </para>
    /// </remarks>
    public static IHostApplicationBuilder AddPersonCheck<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TCheck>(this IHostApplicationBuilder builder)
        where TCheck : class, IPersonCheck
    {
        if (builder.Services.Any(descriptor => descriptor.ServiceType == typeof(IPersonCheck)))
        {
            throw new InvalidOperationException("An IPersonCheck is already registered. Call AddPersonCheck only once.");
        }

        builder.Services.AddScoped<IPersonCheck, TCheck>();
        ServiceUnavailableHandler.AddTo(builder.Services);
        return builder;
    }
}

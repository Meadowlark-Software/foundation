using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Web.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register the source of a signed-in person's roles.</summary>
public static class PersonRolesHostApplicationBuilderExtensions
{
    /// <summary>
    /// Registers <typeparamref name="TRoles"/> to add each signed-in person's roles as <c>Role</c> claims on every request.
    /// </summary>
    /// <typeparam name="TRoles">The type of the roles source, resolved from each request's scope.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException">An <see cref="IPersonRoles"/> is already registered.</exception>
    /// <remarks>
    /// <para>
    /// The roles are fetched once per request, only for an endpoint that does not allow anonymous requests.
    /// <c>RequireRole</c> and <c>User.IsInRole</c> read them, and the session endpoint returns them. Roles from the
    /// provider, by <c>SignIn:OpenId:RoleClaim</c>, are kept too.
    /// </para>
    /// <para>
    /// The roles are added during authentication, after routing, and never stored in the cookie, so <c>UseAuthentication</c>
    /// must follow <c>UseRouting</c>, and middleware outside an endpoint sees no roles.
    /// </para>
    /// <para>
    /// When <typeparamref name="TRoles"/> throws <see cref="PersonRolesUnavailableException"/>, every such request is
    /// answered 503 before authorization, so no check runs without the roles. The 503 is written by an
    /// <c>IExceptionHandler</c> that <c>UseProblemAnswers</c> runs; without it, the request fails with the exception, which
    /// still lets no one in.
    /// </para>
    /// </remarks>
    public static IHostApplicationBuilder AddPersonRoles<TRoles>(this IHostApplicationBuilder builder)
        where TRoles : class, IPersonRoles
    {
        if (builder.Services.Any(descriptor => descriptor.ServiceType == typeof(IPersonRoles)))
        {
            throw new InvalidOperationException("AddPersonRoles was called twice; a person's roles come from one place.");
        }

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<IPersonRoles, TRoles>();
        builder.Services.AddScoped<IClaimsTransformation, PersonRolesTransformation>();
        ServiceUnavailableHandler.AddTo(builder.Services);
        return builder;
    }
}

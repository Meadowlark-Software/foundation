using System.Diagnostics.CodeAnalysis;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
    public static IHostApplicationBuilder AddPersonRoles<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TRoles>(this IHostApplicationBuilder builder)
        where TRoles : class, IPersonRoles
    {
        RefuseASecondSource(builder.Services);
        builder.Services.AddScoped<IPersonRoles, TRoles>();
        return AddTransformation(builder);
    }

    /// <summary>
    /// Registers <typeparamref name="TRoles"/> as <see cref="AddPersonRoles{TRoles}(IHostApplicationBuilder)"/> does, and
    /// caches its answers, for a source that costs more than a one-row read, such as another process.
    /// </summary>
    /// <typeparam name="TRoles">The type of the roles source, resolved from a scope of its own for each call.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <param name="caching">The caching durations, such as <c>new PersonRolesCaching()</c> for the defaults.</param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException">An <see cref="IPersonRoles"/> is already registered.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A duration in <paramref name="caching"/> is not positive, or its <see cref="PersonRolesCaching.LastKnownLimit"/> is
    /// shorter than its <see cref="PersonRolesCaching.FreshFor"/>.
    /// </exception>
    /// <remarks>
    /// The answers are kept in memory, one set per process, and read with the registered <see cref="TimeProvider"/>. A
    /// call to <typeparamref name="TRoles"/> is shared by the requests that ask for the same person at the same moment and
    /// may outlive the request that started it, so it is given its own scope and cancellation token. A source that cannot
    /// answer throws <see cref="PersonRolesUnavailableException"/>; any other exception fails the waiting requests.
    /// </remarks>
    public static IHostApplicationBuilder AddPersonRoles<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TRoles>(this IHostApplicationBuilder builder, PersonRolesCaching caching)
        where TRoles : class, IPersonRoles
    {
        caching.Check();
        RefuseASecondSource(builder.Services);
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddScoped<TRoles>();
        builder.Services.AddSingleton(caching);
        builder.Services.AddSingleton<IPersonRoles, CachedPersonRoles<TRoles>>();
        return AddTransformation(builder);
    }

    private static void RefuseASecondSource(IServiceCollection services)
    {
        if (services.Any(descriptor => descriptor.ServiceType == typeof(IPersonRoles)))
        {
            throw new InvalidOperationException("An IPersonRoles is already registered. Call AddPersonRoles only once.");
        }
    }

    private static IHostApplicationBuilder AddTransformation(IHostApplicationBuilder builder)
    {
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<IClaimsTransformation, PersonRolesTransformation>();
        ServiceUnavailableHandler.AddTo(builder.Services);
        return builder;
    }
}

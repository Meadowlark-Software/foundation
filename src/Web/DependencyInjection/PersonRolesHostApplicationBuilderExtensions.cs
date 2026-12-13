using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Web.DependencyInjection;

/// <summary>Registers where a signed-in person's roles come from.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class PersonRolesHostApplicationBuilderExtensions
{
    /// <summary>
    /// Gives each request's signed-in person the roles <typeparamref name="TRoles"/> says they have, as <c>Role</c>
    /// claims, asked once a request, from its scope, so it may read the service's database. <c>RequireRole</c> and
    /// <c>User.IsInRole</c> then read them, and the session endpoint answers them, for the client to show only what the
    /// person may use. Roles from the provider, by <c>SignIn:OpenId:RoleClaim</c>, stay beside them. They are asked for
    /// only for a request routed to an endpoint that does not allow anonymous requests. When <typeparamref name="TRoles"/>
    /// throws <see cref="PersonRolesUnavailableException"/>, every such request is answered 503, before authorization
    /// decides, so no check, not even one that refuses a person for a role they have, runs without the roles.
    /// </summary>
    /// <remarks>
    /// The 503 is written by an <c>IExceptionHandler</c> it registers, which the problem answers of
    /// <c>UseProblemAnswers</c> run; without them, the request fails with the exception, which still lets no one in.
    /// </remarks>
    /// <exception cref="InvalidOperationException">It was called before, with these roles or others.</exception>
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

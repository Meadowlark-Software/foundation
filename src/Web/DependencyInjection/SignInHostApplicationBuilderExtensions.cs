using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Web.DependencyInjection;

/// <summary>Registers sign-in by a session cookie, for an API that serves its own client.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class SignInHostApplicationBuilderExtensions
{
    /// <summary>
    /// Signs people in with a <c>__Host-session</c> cookie, sent only to this host, over HTTPS, from its own pages, and
    /// never to scripts. A session ends after <c>SignIn:IdleTimeout</c> unused (an hour unless set) and
    /// <c>SignIn:MaxAge</c> after signing in (twelve hours unless set). A request that needs a session and has none is
    /// answered 401, and one its person may not make 403, never a redirect. Every endpoint needs a signed-in person unless
    /// it allows anonymous requests, as the client's pages do. Call <c>UseAuthentication</c> and <c>UseAuthorization</c>
    /// after <c>UseRouting</c>.
    /// </summary>
    /// <remarks>
    /// A service's own cookie events, set with the overload that takes <c>configure</c> or with
    /// <c>Configure&lt;CookieAuthenticationOptions&gt;</c> on the cookie scheme, run with the package's:
    /// <c>OnValidatePrincipal</c> only for a session within its age limit, and <c>OnSigningIn</c> after the package's.
    /// The redirect events stay the package's.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The idle timeout is not above zero, or is longer than the age limit.</exception>
    public static IHostApplicationBuilder AddCookieSignIn(this IHostApplicationBuilder builder)
    {
        var settings = builder.Configuration.GetSection(SignInSettings.SectionName).Get<SignInSettings>() ?? new SignInSettings();
        settings.ThrowIfInvalid();

        builder.Services.AddSingleton(settings);
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
        builder.Services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .Configure<TimeProvider>(settings.ApplyTo)
            .PostConfigure<TimeProvider>(settings.ApplyEventsTo);
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        return builder;
    }

    /// <summary>
    /// Signs people in as <see cref="AddCookieSignIn(IHostApplicationBuilder)"/> does, then lets
    /// <paramref name="configure"/> add to the session cookie's options, such as an <c>OnValidatePrincipal</c> event that
    /// checks the person may still sign in. Its events run with the package's, as that method says.
    /// </summary>
    /// <exception cref="InvalidOperationException">The idle timeout is not above zero, or is longer than the age limit.</exception>
    public static IHostApplicationBuilder AddCookieSignIn(this IHostApplicationBuilder builder, Action<CookieAuthenticationOptions> configure)
    {
        builder.AddCookieSignIn();
        builder.Services.Configure(CookieAuthenticationDefaults.AuthenticationScheme, configure);
        return builder;
    }
}

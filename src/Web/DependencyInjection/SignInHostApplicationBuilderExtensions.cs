using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Platform.DependencyInjection;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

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
    /// it allows anonymous requests, as the client's pages do. <c>UseWebDefaults</c> then calls <c>UseAuthentication</c>
    /// and <c>UseAuthorization</c>; a pipeline of its own calls them after <c>UseRouting</c>. Signing out, or
    /// <see cref="IPersonSignOuts"/>, which it registers, ends every session of the person signed in before then, in
    /// every browser and on every instance that shares the app's <c>IDistributedCache</c>: one the app registers, such as
    /// Redis's, before or after this call, or else one in this process alone, which only one instance can share, and
    /// which is logged as a warning at start outside Development. There the app also refuses to start, with an
    /// <see cref="InvalidOperationException"/>, unless it says where the data protection keys that open the sessions are
    /// kept, such as with <c>AddPostgresDataProtection</c>, before or after this call.
    /// </summary>
    /// <remarks>
    /// A service's own cookie events, set with the overload that takes <c>configure</c> or with
    /// <c>Configure&lt;CookieAuthenticationOptions&gt;</c> on the cookie scheme, run with the package's:
    /// <c>OnValidatePrincipal</c> only for a session within its age limit, and <c>OnSigningIn</c> after the package's.
    /// The redirect events stay the package's. The app refuses to start, with an <see cref="OptionsValidationException"/>
    /// naming each change, if anything changed the cookie's name, path, domain, <c>SecurePolicy</c>, <c>HttpOnly</c> or
    /// <c>SameSite</c>, which keep it to this host, over HTTPS, from the site's own pages and away from scripts. With the
    /// cache out of reach, a session stands by its age alone, rather than everyone being signed out, and signing out still
    /// clears that browser's cookie; both are logged. A call to the cache is given up after a second, and after a read
    /// fails the cache is not read for ten seconds, so an outage slows a request by a second at most and the rest not at all.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The idle timeout is not above zero, or is longer than the age limit.</exception>
    public static IHostApplicationBuilder AddCookieSignIn(this IHostApplicationBuilder builder) =>
        builder.AddCookieSignIn(signIn => signIn);

    /// <summary>
    /// Signs people in as <see cref="AddCookieSignIn(IHostApplicationBuilder)"/> does, with the settings
    /// <paramref name="configure"/> returns from those bound from the <c>SignIn</c> section, such as
    /// <c>signIn =&gt; signIn with { IdleTimeout = TimeSpan.FromMinutes(20) }</c>; then, if given,
    /// <paramref name="configureCookie"/> sets the session cookie's events, as
    /// <see cref="AddCookieSignIn(IHostApplicationBuilder, Action{CookieAuthenticationOptions})"/> says. A value
    /// <paramref name="configure"/> sets wins over configuration; one it leaves keeps what configuration says.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The idle timeout <paramref name="configure"/> returns is not above zero, or is longer than the age limit, and the
    /// message names each setting by its configuration key; or cookie sign-in is already registered.
    /// </exception>
    public static IHostApplicationBuilder AddCookieSignIn(
        this IHostApplicationBuilder builder,
        Func<SignInSettings, SignInSettings> configure,
        Action<CookieAuthenticationOptions>? configureCookie = null)
    {
        if (builder.Services.Any(descriptor => descriptor.ServiceType == typeof(SignInSettings)))
        {
            throw new InvalidOperationException(
                "AddCookieSignIn was called twice; call it once, with every setting, and before AddOpenIdSignIn, which calls it when nothing has.");
        }

        var settings = configure(builder.Configuration.GetSection(SignInSettings.SectionName).Get<SignInSettings>() ?? new SignInSettings());
        SettingsCheck.ThrowIfAny(new SettingsCheck(SignInSettings.SectionName)
            .RejectUnknownKeys(builder.Configuration, typeof(SignInSettings), typeof(OpenIdSignInSection))
            .Validate(settings));

        builder.Services.AddSingleton(settings);
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
        builder.Services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .Configure<TimeProvider>(settings.ApplyTo)
            .PostConfigure<TimeProvider>(settings.ApplyEventsTo)
            .ValidateOnStart();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<CookieAuthenticationOptions>, SessionCookieValidation>());

        // In this process only, unless the app registers a cache every instance shares, before or after this call.
        builder.Services.AddDistributedMemoryCache();
        builder.Services.TryAddSingleton<DistributedCacheSignOuts>();
        if (!builder.Services.Any(descriptor => descriptor.ServiceType == typeof(IPersonSignOuts)))
        {
            builder.Services.Forward<IPersonSignOuts, DistributedCacheSignOuts>();
        }

        if (!ApiDocumentBuild.IsRunning)
        {
            builder.Services.AddHostedService<SessionKeysCheck>();
            builder.Services.AddHostedService<InProcessSignOutsCheck>();
        }
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        if (configureCookie is not null)
        {
            builder.Services.Configure(CookieAuthenticationDefaults.AuthenticationScheme, configureCookie);
        }

        return builder;
    }

    /// <summary>
    /// Signs people in as <see cref="AddCookieSignIn(IHostApplicationBuilder)"/> does, then lets
    /// <paramref name="configure"/> set the session cookie's events, such as an <c>OnValidatePrincipal</c> that checks the
    /// person may still sign in, which run with the package's as that method says. It is the place for events only: the
    /// cookie's name, path, domain, <c>SecurePolicy</c>, <c>HttpOnly</c> and <c>SameSite</c> stay the package's.
    /// </summary>
    /// <exception cref="InvalidOperationException">The idle timeout is not above zero, or is longer than the age limit.</exception>
    /// <exception cref="OptionsValidationException">
    /// As the app starts: <paramref name="configure"/> changed the cookie's name, path, domain, <c>SecurePolicy</c>,
    /// <c>HttpOnly</c> or <c>SameSite</c>; the message names each change.
    /// </exception>
    public static IHostApplicationBuilder AddCookieSignIn(this IHostApplicationBuilder builder, Action<CookieAuthenticationOptions> configure) =>
        builder.AddCookieSignIn(signIn => signIn, configure);
}

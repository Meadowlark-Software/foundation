using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register session cookie sign-in, for an API that serves its own client.</summary>
public static class SignInHostApplicationBuilderExtensions
{
    /// <summary>
    /// Registers sign-in with a <c>__Host-session</c> cookie that is host-only, Secure, SameSite=Strict, and HttpOnly, and
    /// requires a signed-in person for every endpoint that does not allow anonymous requests.
    /// </summary>
    /// <param name="builder">The host application builder.</param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    /// The idle timeout is not positive or is longer than the maximum age, the <c>SignIn</c> section holds a key the package
    /// does not read, or cookie sign-in is already registered.
    /// </exception>
    /// <remarks>
    /// <para>
    /// A session ends after <c>SignIn:IdleTimeout</c> unused (one hour by default) and <c>SignIn:MaxAge</c> after sign-in
    /// (12 hours by default). It also ends when the browser closes, unless <c>SignIn:IsPersistent</c> is set. A request with no session is answered 401, and a forbidden one 403, never a redirect.
    /// <c>UseWebDefaults</c> then adds <c>UseAuthentication</c> and <c>UseAuthorization</c>; a custom pipeline adds them
    /// after <c>UseRouting</c>.
    /// </para>
    /// <para>
    /// Signing out ends every earlier session of the person, as <see cref="IPersonSignOuts"/> does. When the service stores
    /// its sessions with <c>AddPostgresSessions</c>, called before or after this method, that ends them, on every instance.
    /// Otherwise this method registers an <see cref="IPersonSignOuts"/>, unless the service has one, that records the
    /// sign-out in the app's <c>IDistributedCache</c>, registered before or after this call, so it reaches every instance
    /// that shares the cache.
    /// </para>
    /// <para>
    /// Each sign-out is kept in the cache for <c>SignIn:MaxAge</c> under the key
    /// <c>Meadowlark.Foundation.Web:signed-out:&lt;person&gt;</c>, so services that share a cache need distinct instance
    /// names, such as Redis's <c>InstanceName</c>. Without a cache, sign-outs are kept in the process: they reach only that
    /// instance and are forgotten when it restarts, so a copy of a session that was signed out opens again until its
    /// <c>SignIn:MaxAge</c>. Outside Development, a warning is logged at startup. When the cache is unreachable, a
    /// session is checked by its age alone, logged as a warning, and signing out still clears the cookie and answers 204,
    /// logged as an error. Each cache call times out after one second, and after a failed read the cache is skipped for ten
    /// seconds.
    /// </para>
    /// <para>
    /// Signing in ends a stored session the browser already had, so the new session gets a new key; the person's other
    /// sessions stay. The session is kept only in the cookie unless the service stores it, such as with
    /// <c>AddPostgresSessions</c> in <c>Meadowlark.Foundation.Persistence.Postgres</c>.
    /// </para>
    /// <para>
    /// Outside Development, the app fails to start with an <see cref="InvalidOperationException"/> unless a data protection
    /// key repository is configured, such as with <c>AddPostgresDataProtection</c> or ASP.NET's
    /// <c>PersistKeysToFileSystem</c> on a mounted volume; otherwise a restart would sign everyone out. It fails with an
    /// <see cref="OptionsValidationException"/> if anything changes the cookie's name, path, domain, <c>SecurePolicy</c>,
    /// <c>HttpOnly</c>, or <c>SameSite</c>. A service's own cookie events, set through
    /// <see cref="AddCookieSignIn(IHostApplicationBuilder, Action{CookieAuthenticationOptions})"/> or
    /// <c>Configure&lt;CookieAuthenticationOptions&gt;</c>, run with the package's: <c>OnValidatePrincipal</c> only for a
    /// session within its age limit, and <c>OnSigningIn</c> after the package's. The redirect events remain the package's,
    /// and <c>EventsType</c> is refused.
    /// </para>
    /// </remarks>
    public static IHostApplicationBuilder AddCookieSignIn(this IHostApplicationBuilder builder) =>
        builder.AddCookieSignIn(signIn => signIn);

    /// <summary>
    /// Registers sign-in as <see cref="AddCookieSignIn(IHostApplicationBuilder)"/> does, with settings changed in code.
    /// </summary>
    /// <param name="builder">The host application builder.</param>
    /// <param name="configure">
    /// A function that returns the settings to use from those bound from the <c>SignIn</c> section, such as
    /// <c>signIn =&gt; signIn with { IdleTimeout = TimeSpan.FromMinutes(20) }</c>. A value it sets overrides configuration.
    /// </param>
    /// <param name="configureCookie">
    /// An optional action that sets the session cookie's events, as
    /// <see cref="AddCookieSignIn(IHostApplicationBuilder, Action{CookieAuthenticationOptions})"/> describes.
    /// </param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    /// The idle timeout is not positive or is longer than the maximum age, with the message naming each setting by its
    /// configuration key; the <c>SignIn</c> section holds a key the package does not read; or cookie sign-in is already
    /// registered.
    /// </exception>
    public static IHostApplicationBuilder AddCookieSignIn(
        this IHostApplicationBuilder builder,
        Func<SignInSettings, SignInSettings> configure,
        Action<CookieAuthenticationOptions>? configureCookie = null)
    {
        if (builder.Services.Any(descriptor => descriptor.ServiceType == typeof(SignInSettings)))
        {
            throw new InvalidOperationException(
                "Cookie sign-in is already registered. Call AddCookieSignIn once, with every setting, and before AddOpenIdSignIn, which calls it if nothing has.");
        }

        var settings = configure(PlainSettings.Bind<SignInSettings>(builder.Configuration, SignInSettings.SectionName));
        // Meadowlark.Foundation.Web.SignIn checks the OpenId section.
        var check = new SettingsCheck(SignInSettings.SectionName).RejectUnknownKeys<SignInSettings>(builder.Configuration, "OpenId");
        ((ICheckedSettings)settings).Check(check);
        SettingsCheck.ThrowIfAny(check);

        builder.Services.AddSingleton(settings);
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
        builder.Services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .Configure<TimeProvider>(settings.ApplyTo)
            .PostConfigure<TimeProvider>(settings.ApplyEventsTo)
            .ValidateOnStart();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<CookieAuthenticationOptions>, SessionCookieValidation>());

        // In this process only, unless the app registers a shared cache, before or after this call.
        builder.Services.AddDistributedMemoryCache();
        builder.Services.TryAddSingleton<IPersonSignOuts, DistributedCacheSignOuts>();
        // Scoped because a service's own IPersonSignOuts may be.
        builder.Services.AddScoped<SessionSignOuts>();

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
    /// Registers sign-in as <see cref="AddCookieSignIn(IHostApplicationBuilder)"/> does, and sets the session cookie's
    /// events.
    /// </summary>
    /// <param name="builder">The host application builder.</param>
    /// <param name="configure">
    /// An action that sets the cookie's events, such as an <c>OnValidatePrincipal</c> that checks the person may still sign
    /// in. The cookie's name, path, domain, <c>SecurePolicy</c>, <c>HttpOnly</c>, and <c>SameSite</c> must not change.
    /// </param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    /// The idle timeout is not positive or is longer than the maximum age, the <c>SignIn</c> section holds a key the package
    /// does not read, or cookie sign-in is already registered; or, at startup, <paramref name="configure"/> set
    /// <c>EventsType</c>.
    /// </exception>
    /// <exception cref="OptionsValidationException">
    /// At startup, <paramref name="configure"/> changed the cookie's name, path, domain, <c>SecurePolicy</c>, <c>HttpOnly</c>,
    /// or <c>SameSite</c>; the message names each change.
    /// </exception>
    public static IHostApplicationBuilder AddCookieSignIn(this IHostApplicationBuilder builder, Action<CookieAuthenticationOptions> configure) =>
        builder.AddCookieSignIn(signIn => signIn, configure);
}

using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web.SignIn.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register sign-in through an OpenID Connect provider into the session cookie.</summary>
public static class OpenIdSignInHostApplicationBuilderExtensions
{
    /// <summary>
    /// Registers sign-in through the OpenID Connect provider that the <c>SignIn:OpenId</c> section names, into the session
    /// that <c>AddCookieSignIn</c> keeps.
    /// </summary>
    /// <param name="builder">The host builder to register with.</param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    /// The <c>SignIn:OpenId</c> section contains a key <see cref="OpenIdSignInSettings"/> does not read; <c>Authority</c> is
    /// not set outside development, except in the build that writes the API's OpenAPI document; or <c>Authority</c> is set
    /// and is not an absolute HTTPS address (or HTTP in development), <c>ClientId</c> or <c>NameClaim</c> is empty,
    /// <c>CallbackPath</c> is not a path on this site, or <c>AllowedPeople</c> is a single value, has a blank or padded entry,
    /// or, outside development, is set and empty. The message names each setting.
    /// </exception>
    /// <remarks>
    /// <para>
    /// Set <c>Authority</c>, <c>ClientId</c>, and, if the provider issued one, <c>ClientSecret</c>. This method calls
    /// <c>AddCookieSignIn</c> unless the service already has; to change the session's timeouts, call it first. The
    /// person's key is the provider's <c>sub</c>, as the <c>NameIdentifier</c> claim, and their name is the claim
    /// <see cref="OpenIdSignInSettings.NameClaim"/> names. The session keeps no other claims except the roles in the claim
    /// <see cref="OpenIdSignInSettings.RoleClaim"/> names. Set <see cref="OpenIdSignInSettings.AllowedPeople"/> to let in only
    /// the people it lists; anyone else is sent back signed out, as after a failed sign-in.
    /// </para>
    /// <para>
    /// <c>MapApi</c> or <c>MapSession</c> then maps <c>&lt;session&gt;/sign-in?returnUrl=/a/place</c>, which redirects
    /// the browser to the provider and, after sign-in, back to that path on this site. Register
    /// <see cref="OpenIdSignInSettings.CallbackPath"/> with the provider as a redirect URI. Any other request without a
    /// session still receives 401, never a redirect. A <c>returnUrl</c> on another site receives 400, naming
    /// <c>returnUrl</c> as <c>notOwnPlace</c>. If the sign-in fails when the provider redirects back, a warning is logged
    /// and the browser is redirected to the <c>returnUrl</c>, signed out. Each address may return from the provider
    /// <c>RateLimits:SignInPermitsPerMinute</c> times a minute, 10 by default; after that, it receives 429.
    /// </para>
    /// <para>
    /// In development with no <c>Authority</c>, people sign in by name instead, at <c>&lt;session&gt;/development</c>,
    /// and a warning is logged. A POST of <c>{ "name": "Ada" }</c> signs in <c>Ada</c>, whose key is
    /// <c>development:Ada</c>. A GET returns 204, which tells the client to show its form. The endpoint exists only in this
    /// case and returns 404 to any address that is not a loopback address.
    /// </para>
    /// <para>
    /// Sign-in uses the authorization code flow with PKCE and the response in the query. The provider's tokens are not
    /// kept. Signing out ends the session here, not at the provider, which may sign the person back in without asking until
    /// its own session ends.
    /// </para>
    /// </remarks>
    public static IHostApplicationBuilder AddOpenIdSignIn(this IHostApplicationBuilder builder) =>
        builder.AddOpenIdSignIn(openId => openId);

    /// <summary>
    /// Registers sign-in as <see cref="AddOpenIdSignIn(IHostApplicationBuilder)"/> does, with settings and provider options
    /// changed in code.
    /// </summary>
    /// <param name="builder">The host builder to register with.</param>
    /// <param name="configure">
    /// A function that returns the settings to use, given those bound from the <c>SignIn:OpenId</c> section, such as
    /// <c>openId =&gt; openId with { NameClaim = "email" }</c>. A value it sets takes precedence over configuration.
    /// </param>
    /// <param name="configureOpenId">
    /// An action that configures the provider's options, such as additional scopes or events; or <see langword="null"/>.
    /// It runs only if a provider is set.
    /// </param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    /// The settings <paramref name="configure"/> returns are invalid, as for
    /// <see cref="AddOpenIdSignIn(IHostApplicationBuilder)"/>, or sign-in through a provider is already registered.
    /// </exception>
    /// <remarks>
    /// <para>
    /// Keep the client secret in configuration, from a secret store or the environment, not in code.
    /// </para>
    /// <para>
    /// The service's events run with the package's. Its <c>OnTokenValidated</c> runs after the principal is reduced to
    /// the person's key, name, and roles; read any other claim from <c>context.SecurityToken</c>. Its
    /// <c>OnRemoteFailure</c> runs before the package's, which redirects the person back signed out unless the service's
    /// handled the response. Set events on <c>options.Events</c>; the app fails to start if <c>options.EventsType</c> is
    /// set.
    /// </para>
    /// <para>
    /// The app fails to start, with an <see cref="OptionsValidationException"/> naming each change, if
    /// <paramref name="configureOpenId"/>, or anything else, changes the response type or mode, PKCE, the nonce, the ID
    /// token's validation, the sign-in scheme, or, outside development, HTTPS for the metadata.
    /// </para>
    /// </remarks>
    public static IHostApplicationBuilder AddOpenIdSignIn(
        this IHostApplicationBuilder builder,
        Func<OpenIdSignInSettings, OpenIdSignInSettings> configure,
        Action<OpenIdConnectOptions>? configureOpenId = null)
    {
        if (builder.Services.Any(descriptor => descriptor.ServiceType == typeof(OpenIdSignIn)))
        {
            throw new InvalidOperationException("AddOpenIdSignIn was called twice. Call it once, with every setting.");
        }

        var check = new SettingsCheck(OpenIdSignInSettings.SectionName).RejectUnknownKeys<OpenIdSignInSettings>(builder.Configuration);
        var settings = configure(OpenIdSignInSettings.Bind(builder.Configuration));
        var development = builder.Environment.IsDevelopment();
        settings.Check(check, development, ApiDocumentBuild.IsRunning);
        SettingsCheck.ThrowIfAny(check);

        // A service that changes the session's settings has already called it, and a second call would add the scheme twice.
        if (!builder.Services.Any(descriptor => descriptor.ServiceType == typeof(SignInSettings)))
        {
            builder.AddCookieSignIn();
        }

        var way = settings.HasProvider ? SignInWay.OpenId
            : development ? SignInWay.Development
            : SignInWay.None;
        builder.Services.AddSingleton(new OpenIdSignIn(way, settings));
        builder.Services.AddSingleton<ISessionSignIn, SignInEndpoints>();
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolverChain.Add(SignInJson.Default));
        if (way != SignInWay.OpenId)
        {
            return builder;
        }

        builder.Services.PostConfigure<RateLimiterOptions>(SignInEndpoints.SendBackWhenLimited);
        builder.Services.AddAuthentication().AddOpenIdConnect();
        builder.Services.AddOptions<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme)
            .Configure(options => settings.ApplyTo(options, development))
            .PostConfigure<ISignInLimit, ILoggerFactory>((options, limit, loggers) => settings.ApplyEventsTo(options, limit, loggers.CreateLogger<OpenIdSignIn>()))
            .ValidateOnStart();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<OpenIdConnectOptions>, OpenIdOptionsValidation>());
        if (settings.AllowedPeople is not null)
        {
            // After AddCookieSignIn's own PostConfigure, and so around its events and the service's.
            builder.Services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
                .PostConfigure<ILoggerFactory>((options, loggers) => settings.ApplyEventsTo(options, loggers.CreateLogger<OpenIdSignIn>()));
        }

        if (configureOpenId is not null)
        {
            builder.Services.Configure(OpenIdConnectDefaults.AuthenticationScheme, configureOpenId);
        }

        return builder;
    }
}

using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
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
    /// The <c>SignIn:OpenId</c> section contains a key <see cref="OpenIdSignInSettings"/> does not read; or, outside
    /// development, <c>SignIn:OpenId:Authority</c> is not set; or it is not an absolute HTTPS address; or
    /// <c>ClientId</c> is not set. The message names each setting. It is not thrown in the build that writes the API's
    /// OpenAPI document.
    /// </exception>
    /// <remarks>
    /// <para>
    /// The section's settings are <c>Authority</c>, <c>ClientId</c> and, if the provider issued one,
    /// <c>ClientSecret</c>. <c>AddCookieSignIn</c> is called unless the service already called it, so call it first to
    /// change the session's timeouts. The person's key is the provider's <c>sub</c>, as the <c>NameIdentifier</c>
    /// claim, and their name is its <c>name</c> claim. The session keeps no other claim but the roles
    /// <see cref="OpenIdSignInSettings.RoleClaim"/> names.
    /// </para>
    /// <para>
    /// <c>MapApi</c> or <c>MapSession</c> then maps <c>&lt;session&gt;/sign-in?returnUrl=/a/place</c>, which redirects
    /// the browser to the provider and, after sign-in, back to that place on this site. The provider redirects to
    /// <c>/signin-oidc</c>, or the section's <c>CallbackPath</c>, which must be registered with it as a redirect URI.
    /// Any other request without a session still gets 401, never a redirect. A <c>returnUrl</c> on another site is
    /// answered 400, naming <c>returnUrl</c> as <c>notOwnPlace</c>. A sign-in that fails on the way back is logged as a
    /// warning and redirected to its place, signed out.
    /// </para>
    /// <para>
    /// In development with no <c>Authority</c>, people sign in by name instead, at <c>&lt;session&gt;/development</c>,
    /// and a warning is logged. A POST of <c>{ "name": "Ada" }</c> there signs in <c>Ada</c>, whose key is
    /// <c>development:Ada</c>, and a GET returns 204, so the client knows to show its form. That endpoint exists only
    /// then, and responds only to loopback addresses, answering anyone else 404, so a host started as Development by
    /// mistake lets no one else sign in.
    /// </para>
    /// <para>
    /// Sign-in uses the authorization code flow with PKCE and the response in the query, because a <c>form_post</c>
    /// response is a cross-site POST, which the cross-site guard rejects. None of the provider's tokens are kept: signing
    /// out ends the session here, not at the provider, which may sign the person straight back in until its own session
    /// ends.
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
    /// the person's key and name, so it reads anything more from <c>context.SecurityToken</c>. Its <c>OnRemoteFailure</c>
    /// runs first; unless it handles the response, the package redirects the person back signed out.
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
            throw new InvalidOperationException("AddOpenIdSignIn was called twice; call it once, with every setting.");
        }

        var settings = configure(
            builder.Configuration.GetSection(OpenIdSignInSettings.SectionName).Get<OpenIdSignInSettings>() ?? new OpenIdSignInSettings());
        var development = builder.Environment.IsDevelopment();
        var check = new SettingsCheck(OpenIdSignInSettings.SectionName).RejectUnknownKeys(builder.Configuration, typeof(OpenIdSignInSettings));
        settings.Check(check, development, ApiDocumentBuild.IsRunning);
        SettingsCheck.ThrowIfAny(check);

        // A service that sets the session's own settings has called it already, and a second call would add the scheme twice.
        if (!builder.Services.Any(descriptor => descriptor.ServiceType == typeof(SignInSettings)))
        {
            builder.AddCookieSignIn();
        }

        var way = settings.HasProvider ? SignInWay.OpenId
            : development ? SignInWay.Development
            : SignInWay.None;
        builder.Services.AddSingleton(new OpenIdSignIn(way, settings));
        builder.Services.AddSingleton<ISessionSignIn, SignInEndpoints>();
        if (way != SignInWay.OpenId)
        {
            return builder;
        }

        builder.Services.AddAuthentication().AddOpenIdConnect();
        builder.Services.AddOptions<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme)
            .Configure(options => settings.ApplyTo(options, development))
            .PostConfigure<ILoggerFactory>((options, loggers) => settings.ApplyEventsTo(options, loggers.CreateLogger<OpenIdSignIn>()))
            .ValidateOnStart();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<OpenIdConnectOptions>, OpenIdOptionsValidation>());
        if (configureOpenId is not null)
        {
            builder.Services.Configure(OpenIdConnectDefaults.AuthenticationScheme, configureOpenId);
        }

        return builder;
    }
}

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

/// <summary>Registers signing people in through an OpenID Connect provider, onto the session cookie.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class OpenIdSignInHostApplicationBuilderExtensions
{
    /// <summary>
    /// Signs people in through the OpenID Connect provider the <c>SignIn:OpenId</c> section names (<c>Authority</c>,
    /// <c>ClientId</c> and, if the provider gave one, <c>ClientSecret</c>), into the session <c>AddCookieSignIn</c> keeps,
    /// which it calls unless the service already has. The person is the provider's <c>sub</c>, as the
    /// <c>NameIdentifier</c> claim, and is named by its <c>name</c> claim. <c>MapApi</c> or <c>MapSession</c> then maps
    /// <c>&lt;session&gt;/sign-in?returnUrl=/a/place</c>, which sends the browser to the provider and, once it has
    /// signed in, back to that place on this site; the provider sends it back to <c>/signin-oidc</c>, or the
    /// <c>CallbackPath</c> the section sets, the redirect URI to register with it. Only that endpoint goes to the provider: any other request without a session is still
    /// answered 401, never a redirect.
    /// <para>
    /// In development with no <c>Authority</c>, it signs people in by name instead, at <c>&lt;session&gt;/development</c>,
    /// and logs a warning as the endpoint is mapped; that endpoint exists only then, and answers only this machine, at a
    /// loopback address, so a host started as Development by mistake lets no one else sign in.
    /// </para>
    /// </summary>
    /// <remarks>
    /// Uses the authorization code flow with PKCE, with the provider's answer in the query, since a <c>form_post</c> answer
    /// is a cross-site POST, which the cross-site guard refuses. Keeps none of the provider's tokens: signing out ends the
    /// session here, not at the provider, which may let the person straight back in until its own session ends.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// Outside development, <c>SignIn:OpenId:Authority</c> is not set; or it is set and is not an absolute HTTPS address, or
    /// <c>ClientId</c> is not set; the message names each setting. Not thrown in the build that writes the API's OpenAPI
    /// document, which signs no one in.
    /// </exception>
    public static IHostApplicationBuilder AddOpenIdSignIn(this IHostApplicationBuilder builder) =>
        builder.AddOpenIdSignIn(openId => openId);

    /// <summary>
    /// Signs people in as <see cref="AddOpenIdSignIn(IHostApplicationBuilder)"/> does, with the settings
    /// <paramref name="configure"/> returns from those bound from the <c>SignIn:OpenId</c> section, such as
    /// <c>openId =&gt; openId with { NameClaim = "email" }</c>; then, if given, <paramref name="configureOpenId"/> sets the
    /// provider's options, such as more scopes or events of the service's own. A value <paramref name="configure"/> sets
    /// wins over configuration; one it leaves keeps what configuration says. The secret belongs in configuration, from a
    /// secret store or the environment, not in code.
    /// </summary>
    /// <remarks>
    /// The service's events run with the package's: its <c>OnTokenValidated</c> after the principal has been cut to the
    /// person's key and name, so it reads anything more from <c>context.SecurityToken</c>; its <c>OnRemoteFailure</c>
    /// first, the package's sending the person back signed out unless it answered. The app refuses to start, with an
    /// <see cref="OptionsValidationException"/> naming each change, if <paramref name="configureOpenId"/>, or anything else,
    /// changed the response type or mode, PKCE, the nonce, the ID token's checks, the sign-in scheme, or, outside
    /// development, HTTPS for the metadata. <paramref name="configureOpenId"/> runs only with a provider set.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// The settings <paramref name="configure"/> returns are invalid, as for
    /// <see cref="AddOpenIdSignIn(IHostApplicationBuilder)"/>, or sign-in through a provider is already registered.
    /// </exception>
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

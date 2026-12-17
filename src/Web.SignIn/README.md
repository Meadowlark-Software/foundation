# Meadowlark.Foundation.Web.SignIn

Sign-in through an OpenID Connect provider, such as Microsoft Entra ID, Google, Auth0 or Keycloak, into the session
cookie of `Meadowlark.Foundation.Web`. It is a separate package so a service that signs no one in, or signs people in
another way, does not depend on the OpenID Connect handler.

Register it with `AddOpenIdSignIn`, from `Meadowlark.Foundation.Web.SignIn.DependencyInjection`:

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddWebDefaults();
builder.AddOpenIdSignIn();
var app = builder.Build();

app.UseWebDefaults();
var api = app.MapApi("api");
```

`AddOpenIdSignIn` calls `AddCookieSignIn` unless the service already has. To change the session's timeouts, call
`AddCookieSignIn(signIn => ...)` first.

## Provider registration

Register the service with the provider as a web application, with `https://<host>/signin-oidc` as its redirect URI, or
the path that `SignIn:OpenId:CallbackPath` sets. A path under the API's prefix, such as `/api/auth/callback`, lets a
client's development server proxy it with the rest of the API.

Set the provider's address in `SignIn:OpenId:Authority`, the client ID in `SignIn:OpenId:ClientId`, and, if the provider
issued one, the secret in `SignIn:OpenId:ClientSecret`. Keep the secret in a secret store or the environment
(`SignIn__OpenId__ClientSecret`), never in a tracked file.

A key in the `SignIn:OpenId` section that `OpenIdSignInSettings` does not read, such as a misspelled setting, stops the
app from starting, with every mistake in the section named in one message.

## Signing in

The client sends the browser to `api/session/sign-in?returnUrl=/a/place`, which `MapApi` maps. It redirects to the
provider, using the authorization code flow with PKCE, and returns to that place on this site, signed in. A place on
another site gets 400 (`returnUrl`: `notOwnPlace`). Only that endpoint redirects to the provider: any other request
without a session still gets 401.

The provider responds in the query, a GET, which the cross-site guard allows. Its correlation cookies are
`SameSite=None`, so they come back with the response, and the session cookie it sets is `SameSite=Strict`. A session the
browser already held ends first, so each sign-in gets a new session, which a cookie copied beforehand does not open. A
sign-in that fails on the way back is logged as a warning and redirected to its place, signed out.

Signing out ends the session here, not at the provider, which may sign the person straight back in until its own session
ends.

## Claims

The person's key, the `NameIdentifier` claim, is the provider's `sub`. Their name, the `Name` claim, is its `name`
claim, or the claim `SignIn:OpenId:NameClaim` names; if the token lacks it, the person has no name unless
`SignIn:OpenId:FallbackNameClaim` names another claim. `SignIn:OpenId:RoleClaim` names a claim whose values become
`Role` claims. The session keeps no other claim and none of the provider's tokens.

`AddOpenIdSignIn` binds the section as an `OpenIdSignInSettings` record, which you can return changed with `with`. A
value set in code takes precedence over configuration:

```csharp
builder.AddOpenIdSignIn(openId => openId with { NameClaim = "email" });
```

The name is stored in the session cookie, returned by `GET /api/session` and shown on the client's page. Some providers
put the person's email in `preferred_username`, as Microsoft Entra External ID does for someone who signed up with it,
so there is no fallback by default. Set one only where showing that claim is acceptable:

```csharp
builder.AddOpenIdSignIn(openId => openId with { FallbackNameClaim = "preferred_username" });
```

## Provider options

The package sets the provider's options. `AddOpenIdSignIn(openId => openId with { ... }, options => ...)` may add scopes
and events. Your `OnTokenValidated` runs on the principal already reduced to the key and name, so read anything more
from `context.SecurityToken`. A change to the response type or mode, PKCE, the nonce, the ID token's validation, the
sign-in scheme or, outside development, HTTPS for the metadata stops the app from starting, naming the change.

## Development

In development with no `SignIn:OpenId:Authority`, people sign in by name instead, and a warning is logged. A POST of
`{ "name": "Ada" }` to `api/session/development` signs in `Ada`, whose key is `development:Ada`, and a GET there returns
204, so the client knows to show its form. That endpoint exists only then, and responds only to requests from a loopback
address, such as the client's development server, so a host started as Development by mistake lets no one else sign in;
to anyone else it returns 404.

Outside development, with no provider, the app fails to start, except in the build that writes the OpenAPI document,
which signs no one in.

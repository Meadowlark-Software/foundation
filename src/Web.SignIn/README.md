# Meadowlark.Foundation.Web.SignIn

Signs people in through an OpenID Connect provider into the session cookie of `Meadowlark.Foundation.Web`, so a
service that signs no one in, or signs them in some other way, does not take the OpenID Connect handler. Registration is
in `Meadowlark.Foundation.Web.SignIn.DependencyInjection`.

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddWebDefaults();
builder.AddOpenIdSignIn();
var app = builder.Build();

app.UseWebDefaults();
var api = app.MapApi("api");
```

`AddOpenIdSignIn` signs people in through any OpenID Connect provider, such as Microsoft Entra ID,
Google, Auth0 or Keycloak, into the session `AddCookieSignIn` keeps, which it calls unless the service already has (to
change the session's timeouts, call `AddCookieSignIn(signIn => ...)` first). Register the service with the provider
as a web application, with `https://<host>/signin-oidc` as its redirect URI, or the path `SignIn:OpenId:CallbackPath`
sets, such as `/api/auth/callback`, under the API's prefix so a client's development server sends it on with the rest
of the API, and give it the provider's address in
`SignIn:OpenId:Authority` and the client ID in `SignIn:OpenId:ClientId`, and, if the provider gave one, its secret in
`SignIn:OpenId:ClientSecret`, from a secret store or the environment (`SignIn__OpenId__ClientSecret`), never a
tracked file. The client sends the browser to `api/session/sign-in?returnUrl=/a/place`, which `MapApi` maps: it goes
to the provider, by the authorization code flow with PKCE, and comes back to that place on this site, signed in; a
place on another site is answered 400 (`returnUrl`: `notOwnPlace`). The person's key, the `NameIdentifier` claim, is
the provider's `sub`, and their name, the `Name` claim, its `name` claim, or `SignIn:OpenId:NameClaim`; a token
without that claim gives a person with no name, unless `SignIn:OpenId:FallbackNameClaim` names a claim to take instead.
The session keeps no other claim and none of the provider's tokens. Only that endpoint goes
to the provider: any other request without a session is still answered 401. The provider answers in the query, a
GET, which the cross-site guard lets through; its correlation cookies are `SameSite=None`, so they come back with
it, and the session cookie it sets, `SameSite=Strict`, goes with every request the client's page makes once it has
loaded. A session the browser already held ends first, so each sign-in gets a new one, which a cookie copied beforehand
does not open. A sign-in that fails on the way back is logged as a warning and sent back to its place, signed out. Signing
out ends the session here, not at the provider, which may let the person straight back in until its own session
ends. The provider's options are the package's to set: `AddOpenIdSignIn(openId => openId with { ... }, options =>
...)` may add scopes and events, and your `OnTokenValidated` runs on the principal already cut to the key and name,
so it reads anything more from `context.SecurityToken`; a change to the response type or mode, PKCE, the nonce, the
ID token's checks, the sign-in scheme or, outside development, HTTPS for the metadata stops the start, naming it. In
development with no `SignIn:OpenId:Authority`, it signs people in by name instead, with a warning in the log: a POST
of `{ "name": "Ada" }` to `api/session/development` signs in `Ada`, whose key is `development:Ada`, and a GET there
answers 204, for the client to show its form. That endpoint exists only then, and answers only a request from a
loopback address, as the client's development server's are, so a host started as Development by mistake, where others
can reach it, lets none of them sign in; to anyone else it answers 404. Outside development, with no provider,
the app refuses to start, except in the build that writes the OpenAPI document, which signs no one in. A key in the
`SignIn:OpenId` section that `OpenIdSignInSettings` does not read, such as a misspelled secret, stops the start too,
with every mistake in the section named in one message.

`AddOpenIdSignIn` takes the `SignIn:OpenId` section as an `OpenIdSignInSettings`, a record to return changed with
`with`; a value set in code wins over configuration:

```csharp
builder.AddOpenIdSignIn(openId => openId with { NameClaim = "email" });
```

The name is in the session cookie, answers `GET /api/session` and shows on the client's page. Some providers put the
person's email in `preferred_username`, as Microsoft Entra External ID does for someone who signed up with it, so the
package takes no fallback on its own; set one only where showing that claim is wanted:

```csharp
builder.AddOpenIdSignIn(openId => openId with { FallbackNameClaim = "preferred_username" });
```

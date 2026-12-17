# Meadowlark.Foundation.Web.SignIn

Sign-in through an OpenID Connect provider, such as Microsoft Entra ID, Google, Auth0 or Keycloak, into the session
cookie of `Meadowlark.Foundation.Web`.

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddWebDefaults();
builder.AddOpenIdSignIn();
var app = builder.Build();

app.UseWebDefaults();
var api = app.MapApi();
```

`AddOpenIdSignIn` is in `Meadowlark.Foundation.Web.SignIn.DependencyInjection`. It is a separate package so a service
that signs no one in, or signs people in another way, does not depend on the OpenID Connect handler.

## Provider

`AddOpenIdSignIn` binds `SignIn:OpenId` to `OpenIdSignInSettings`. Register the service with the provider as a web
application whose redirect URI is `https://<host>/signin-oidc`, or the path `CallbackPath` sets, and give the provider's
address and the client ID. Keep a client secret in a secret store or the environment, never in a tracked file.

```shell
SignIn__OpenId__Authority=https://login.microsoftonline.com/<tenant>/v2.0
SignIn__OpenId__ClientId=<client id>
SignIn__OpenId__ClientSecret=<client secret>
```

## Signing in

The client sends the browser to `api/session/sign-in?returnUrl=/a/place`, which `MapApi` maps. It redirects to the
provider and returns to that place on this site, signed in. Signing out ends the session here, not at the provider.

## Claims

The person's key is the provider's `sub`, which `PersonKey` in `Meadowlark.Foundation.Hosting` returns. Their name and
roles come from the claims `OpenIdSignInSettings` names; the session keeps no other claim and none of the provider's
tokens. A value set in code takes precedence over configuration:

```csharp
builder.AddOpenIdSignIn(openId => openId with { NameClaim = "email", RoleClaim = "roles" });
```

## Provider options

The second argument of `AddOpenIdSignIn` adds scopes and events to the provider's options. A change to what keeps
sign-in safe, such as PKCE or the ID token's validation, stops the app from starting.

```csharp
builder.AddOpenIdSignIn(openId => openId, options => options.Scope.Add("email"));
```

## Development

In development with no `SignIn:OpenId:Authority`, people sign in by name instead, at `api/session/development`, from
the same machine only. Outside development, the app fails to start without a provider.

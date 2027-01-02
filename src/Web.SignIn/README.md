# Meadowlark.Foundation.Web.SignIn

Use this package to sign people in through an OpenID Connect provider, such as Microsoft Entra ID, Google, Auth0, or
Keycloak, into the session cookie of `Meadowlark.Foundation.Web`.

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddWebDefaults();
builder.AddOpenIdSignIn();
var app = builder.Build();

app.UseWebDefaults();
var api = app.MapApi();
```

`AddOpenIdSignIn` is in `Meadowlark.Foundation.Web.SignIn.DependencyInjection`.

## Provider

`AddOpenIdSignIn` binds `SignIn:OpenId` to `OpenIdSignInSettings`. Register the service with the provider as a web
application with the redirect URI `https://<host>/signin-oidc`, then set the provider's address and the client ID. Keep
a client secret in a secret store or the environment, never in a tracked file.

```shell
SignIn__OpenId__Authority=https://login.microsoftonline.com/<tenant>/v2.0
SignIn__OpenId__ClientId=<client id>
SignIn__OpenId__ClientSecret=<client secret>
```

## Signing in

Have the client navigate to `api/session/sign-in?returnUrl=/a/place`, which `MapApi` maps. The browser goes to the
provider and returns to that path on this site, signed in. Signing out ends the session here, not at the provider.

If the sign-in fails, such as when the person cancels it or the provider cannot be reached, the browser returns to the
same path, signed out. The reason is in the log, and `Session.signInFailed` in `@meadowlark-software/angular` tells the
client's sign-in page to say so.

## Who may sign in

By default, everyone the provider signs in gets a session. For a private app, list the people it is for in
`OpenIdSignInSettings.AllowedPeople`, each by an email address or by the provider's `sub`.

```shell
SignIn__OpenId__AllowedPeople__0=ada@example.com
SignIn__OpenId__AllowedPeople__1=248289761001
```

An email address counts only if the provider says it is verified. Google does; for Microsoft Entra ID, which does not,
list the `sub`, which the log gives when someone is refused. A person taken off the list loses their sessions when the
app restarts.

## Claims

The person's key is the provider's `sub`, which `PersonKey` in `Meadowlark.Foundation.Hosting` returns. Their name and
roles come from the claims `OpenIdSignInSettings` names, which you can set in configuration or in code:

```csharp
builder.AddOpenIdSignIn(openId => openId with { NameClaim = "email", RoleClaim = "roles" });
```

## Provider options

Use the second argument of `AddOpenIdSignIn` to add scopes and events to the provider's options.

```csharp
builder.AddOpenIdSignIn(openId => openId, options => options.Scope.Add("email"));
```

## Native AOT

This package works in an app published with native AOT. See the README of `Meadowlark.Foundation.Web` for what the app
must do.

## Development

In development with no `SignIn:OpenId:Authority`, people sign in by name instead, at `api/session/development`, from
the same machine only.

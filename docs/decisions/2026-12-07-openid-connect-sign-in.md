# The Web package signs people in through any OpenID Connect provider

**Question.** A repository made by the templates kept sessions but signed no one in, so its client's first run answered
every call 401, and each service would have written its own sign-in. How should a service sign people in by default?

**Choice.** `AddOpenIdSignIn` in `Meadowlark.Foundation.Web` signs people in through the one OpenID Connect provider the
`SignIn:OpenId` section names, by the authorization code flow with PKCE, into the cookie session `AddCookieSignIn`
keeps, with the provider's `sub` as the person's key. The provider answers in the query and redirects to `/signin-oidc`,
ASP.NET's default. With no provider, the package signs people in by name in development, and the app refuses to start
anywhere else. The package references `Microsoft.AspNetCore.Authentication.OpenIdConnect` and
`Meadowlark.Foundation.Hosting`, whose `ApiDocumentBuild` lets the build that writes the OpenAPI document, which runs
the API as Production with no settings, start without a provider.

The alternatives: ASP.NET Identity with local passwords, which would make each service store and reset passwords;
`Microsoft.Identity.Web`, which ties the package to Entra ID; and a `form_post` answer, the provider's other common
mode, which is a cross-site POST the cross-site guard refuses, so the guard would need a hole for the callback. A
callback under the API's prefix, such as `api/session/signed-in`, was rejected because the prefix is known only once the
endpoints are mapped, after the handler's options must be fixed and checked.

**Reason.** Every provider a service is likely to use, such as Entra ID, Google, Auth0, or Keycloak, speaks OpenID
Connect, so one implementation serves them all from configuration, and passwords stay with the provider. The query
answer is a GET, which the guard already lets through, and the session cookie it sets, `SameSite=Strict`, goes with
every request the client's page makes once loaded. Signing in by name in development lets a new repository run with no
provider at all.

**Revisit** when a service needs more than one provider, sign-out at the provider, or a provider that answers only by
`form_post`.

# Meadowlark.Foundation.Web.SignIn changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.5.0 (2026-12-10)

- **Changed** A provider's ID token without the name claim gives a person with no name, rather than one named by its
  `preferred_username`, which providers such as Microsoft Entra External ID fill with the person's email, so the email
  no longer reaches the session cookie, `GET /api/session` or the client's page.
- **Added** `OpenIdSignInSettings.FallbackNameClaim` (`SignIn:OpenId:FallbackNameClaim`), the claim to take as the name
  when the ID token lacks the name claim; unset by default.
- **Fixed** References `Microsoft.Bcl.Cryptography` 11.0.1, so an app no longer gets the 10.0.2 that
  `Microsoft.IdentityModel.Tokens` asks for, which has a high-severity advisory (GHSA-jhxf-6qff-p2jg) and made its
  restore warn NU1903.
- **Upgrading** To keep showing `preferred_username` for a person whose token has no name, set
  `SignIn:OpenId:FallbackNameClaim` to `preferred_username`, or `openId with { FallbackNameClaim = "preferred_username" }`.

## 0.4.0 (2026-12-09)

- **Changed** Requires `Meadowlark.Foundation.Web` 0.10.0, which signs a person out everywhere when they sign out,
  refuses to start outside Development when `AllowedHosts` is `*` or not set, limits a request body to a megabyte, and
  answers a path under `/health` 404 rather than with a client page.
- **Upgrading** Follow the Upgrading entries of `Meadowlark.Foundation.Web` 0.10.0, which this version brings with it.

## 0.3.0 (2026-12-08)

- **Changed** Requires `Meadowlark.Foundation.Web` 0.9.0, which marks the API's answers `Cache-Control: private,
  no-store` unless an endpoint says otherwise.
- **Upgrading** Follow the Upgrading entries of `Meadowlark.Foundation.Web` 0.9.0, which this version brings with it.

## 0.2.0 (2026-12-08)

- **Fixed** The development sign-in asks for the person's roles before it signs them in, so an `IPersonRoles` that
  throws `PersonRolesUnavailableException` answers 503 and sets no session, rather than a 500 after the cookie was set.

- **Changed** Requires `Meadowlark.Foundation.Web` 0.8.0, which answers 503 when a person's roles cannot be found out,
  asks for them only for an endpoint that needs someone signed in, and references `Microsoft.AspNetCore.OpenApi`.
- **Upgrading** Follow the Upgrading entries of `Meadowlark.Foundation.Web` 0.8.0, which this version brings with it.

## 0.1.1 (2026-12-08)

- **Changed** Depends on `Meadowlark.Foundation.Web` 0.7.1, which keeps Astro's hashed `_astro` files for a year.

## 0.1.0 (2026-12-08)

- **Added** `AddOpenIdSignIn` and `OpenIdSignInSettings`, moved from `Meadowlark.Foundation.Web` 0.6.0 and otherwise
  unchanged: sign-in through an OpenID Connect provider into the session cookie, and by name in development with no
  provider. They are in `Meadowlark.Foundation.Web.SignIn.DependencyInjection` and `Meadowlark.Foundation.Web.SignIn`.

# Web fits an API for its generated client

**Question.** Factor and Quartermaster each kept code beside Web for the same needs: a sign-in controller the OpenAPI
document describes, a 503 for a backend that is down, API answers no one keeps, a document fit for generated client
types, and a test client that keeps the session's Secure cookie. Where Web had a place for each, which shape should it
take?

**Choice.**

- `[SessionSignIn(..., Documented = true)]` keeps the actions in the API explorer. Honoring an explicit
  `[ApiExplorerSettings]` was the alternative, but its `IgnoreApi` is false by default, so the attribute's presence
  would carry the meaning and its value would not.
- `ServiceUnavailableException` is sealed, beside `PersonRolesUnavailableException`, and one handler answers both.
  Deriving the roles' exception from it was the alternative, but `MF0002` allows only a sealed or abstract class, and an
  abstract base would need a third, concrete type for the common case. `WebDefaults.ServiceUnavailableExceptions` lists
  other libraries' exception types to answer the same way, such as a message bus's `TimeoutException`, which a service
  could otherwise convert only by catching it at every call.
- `Cache-Control: private, no-store` is added by `UseSecurityHeaders` for the API's prefix, as the answer starts and
  only when the answer has none, so `CacheAnswers` and an endpoint's own header win. An attribute or convention on
  each endpoint was the alternative, which is what the apps had and forgot on new controllers.
- `FitForGeneratedClients(title)` is one opt-in, not one per change, since both apps need all of them for the same
  reason; the web defaults' number handling and always-written nulls make each of them right.
- `KeptOpenApiDocument` throws its own exception, since Web.Testing does not reference xUnit, and checks either the
  served document or one made from a built app, since Factor's host cannot start in a test.

**Reason.** Each keeps the default safe and the opt-in a single word where the apps had to write a class.

**Revisit** when a service needs an answer under the API's prefix that a proxy may keep without `CacheAnswers`, or a
document whose properties are optional though never null, such as one written with `WhenWritingNull`.

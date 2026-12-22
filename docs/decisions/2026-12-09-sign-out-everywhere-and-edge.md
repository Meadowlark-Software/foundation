# Web signs a person out everywhere and guards the edge

**Question.** Ending a session cleared only the browser's own cookie, so a copy, or the person's session on another
device, stood until it timed out; Factor kept its own record of sign-outs in Redis to stop that. Both apps also set
Kestrel's limits themselves, or not at all, and Quartermaster ran in production with `"AllowedHosts": "*"`. Where should
Web keep the sign-outs, what should happen when they cannot be read or written, and how strict should the edge be?

**Choice.**

- The record lives in Web, beside the session cookie, in the cookie's own events: `OnSigningOut` records the time for
  the request's person and `OnValidatePrincipal` refuses a session signed in strictly before it, since the development
  sign-in signs one person out and the next in within one request. Keying by the request's person, not the session
  being ended, means refusing a stale session on its way in records nothing, so the person's next sign-in stands.
  `IPersonSignOuts` lets a service sign someone else out, as `IPersonSessions` does for sessions kept in Postgres.
- It is kept in the app's `IDistributedCache`, which the app chooses. With none registered, `AddCookieSignIn` registers
  the in-process one rather than refusing to start: a service run as one instance then gets the whole guarantee. One run
  as several gets it per instance, which is still more than before, and logs a warning as it starts outside Development.
  Refusing to start was the alternative, but it would make every service add a shared cache to take this version,
  whether it needs one or not.
- With the cache out of reach, a session stands by its age alone, as Factor's did, rather than every request being
  refused or answered 503: the outage would otherwise sign everyone out or take the site down with the cache. Signing
  out still clears the browser's cookie and answers 204, as a person leaving a shared computer must not be kept signed
  in there because the cache is down. Both are logged. Every request with a session reads the cache, so a cache that
  hangs would otherwise make failing open an outage of its own: each call is given up after a second, and after a read
  fails the cache is skipped for ten seconds, so an outage costs one request a second at most and the rest nothing.
  `SignOutEverywhereAsync` throws instead, since an administrator barring someone must know it did not happen.
- The body limit reads ASP.NET's own `Kestrel:Limits:MaxRequestBodySize` rather than a section of the package's, so
  there is one key for it, and sets a megabyte when it is not set, where Kestrel allows about 28 MB. JSON requests need
  far less; an upload says so on its endpoint.
- Outside Development, an `AllowedHosts` of `*`, or none, refuses to start rather than warning, as the maintainer chose,
  though it breaks Quartermaster's production settings. It is checked as the host starts, with `ValidateOnStart`, so it
  names the setting as every other start-up check does, except in the build that writes an API's OpenAPI document,
  which starts the host as Production but answers no request.

**Reason.** A sign-out should mean the person is signed out, wherever their sessions are, without the cache becoming a
new way to take the site down; and a deployed service should answer only for its own names, which a warning in a log
nobody reads does not ensure.

**Revisit** when a service needs a sign-out that fails closed, such as one whose sessions reach money, or when Web
gains a shared store of its own, such as for Data Protection, that could keep the sign-outs instead of the cache.
Sessions kept in Postgres since became such a store: see
[`2026-12-21-postgres-sessions-end-everywhere.md`](2026-12-21-postgres-sessions-end-everywhere.md).

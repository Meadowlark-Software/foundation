# A private app lists who may sign in, and brings its own store for sign-outs

**Question.** An app for a few people, run as one instance with no Postgres, wrote its own sign-in code: a list of who
may use it, a cookie that outlives the browser, and a cache that keeps sign-outs across a restart. Which of these
should the packages do?

**Choice.**

- `Web.SignIn` takes a list, `SignIn:OpenId:AllowedPeople`. An entry with an `@` is an email address and is never
  compared with a `sub`, since a provider may let a person choose a `sub` that looks like someone else's address.
- The verified address that let a person in is kept as a property of the session, not as a claim, so each request can
  check it again and no endpoint returns it. The check wraps the cookie's events rather than registering an
  `IPersonCheck`, of which a service may have only one, its own.
- A key that is present but binds to nothing counts as an empty list, because the binder gives `null`, which lets
  everyone in, for `[]`, an empty value, and a single value.
- `Web` takes `SignIn:IsPersistent`, off by default.
- `Web` does not keep sign-outs in a file. Its README and its startup warning say that a restart forgets them, and an
  app whose sessions outlast a restart registers an `IDistributedCache` that persists.

**Reason.** The list and the cookie are settings, the same for every such app. A file for sign-outs would need a
setting for its place, writes that survive a crash, a rule for a file that cannot be read, and a guard against two
instances sharing it, all to repeat what `IDistributedCache` already lets an app plug in. Data protection's key
repository, which every such app has, was the other place for them, but it has no expiry, and ASP.NET reads everything
in it as a key.

**Revisit** when a second app writes its own cache only to keep sign-outs.

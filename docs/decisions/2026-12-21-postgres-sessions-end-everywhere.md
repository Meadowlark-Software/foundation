# Sessions kept in Postgres are ended by deleting them

**Question.** There were two ways to sign a person out everywhere: `IPersonSignOuts` in Web, which recorded the time in
an `IDistributedCache` for each request to check, and `IPersonSessions` in Persistence.Postgres, which deleted the
person's sessions. Signing out used the first even when every session was in Postgres, so a service with no shared cache
ended the person's other sessions on one instance only, and warned of it as it started. Which should there be?

**Choice.**

- There is one interface, `IPersonSignOuts`, in Hosting, beside `PersonKey`, since Web and Persistence.Postgres both
  reference it and neither references the other.
- `AddPostgresSessions` registers one that deletes the person's rows, in place of any other. Web's cookie calls
  whichever is registered, and checks the cache only when it is Web's own.
- It runs in a scope of its own, as the ticket store does, rather than on the caller's context, so it is the same
  singleton for every caller. It no longer joins the caller's transaction, as `IPersonSessions` did.

Keeping the times of sign-outs in a Postgres table was the alternative. It needs a migration in every service and
another read on every request, to refuse sessions whose rows could be deleted instead.

**Reason.** A session that is a row ends when the row is gone, on every instance, with nothing more to keep, to read, or
to fail.

**Revisit** if a service needs a person barred and signed out in one transaction.

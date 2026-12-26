# Secrets in paths are hidden by prefix, as telemetry is exported

**Question.** A private calendar feed's address holds its token, so every trace of a request to it, and the scope of every
log record written meanwhile, held the token. Finch overwrote the span's path, and turned scopes off for its whole API.
How should a service keep such a secret out of telemetry and keep its scopes?

**Choice.** `ServiceDefaultSettings.SecretPaths` lists the part of each path before the secret. What follows it is hidden
in span names and tags, and in the messages, values, and scopes of log records, before anything is exported.

**Reason.** Marking the endpoint was the alternative, and reads better beside the route. But ASP.NET Core opens the
request's scope and logs its address before it routes the request, so nothing yet knows the endpoint, and a request that
matches no endpoint has none. A prefix works at every stage, and in any text that repeats the path.

A log processor cannot change a record's scopes, so a second logger provider hands OpenTelemetry's a view of them with the
paths hidden. It uses only public interfaces, and depends on the logger factory giving providers their scopes in the
order they are registered, which a test checks.

An exception's text is not changed, because a record's exception cannot be replaced without losing its type and stack.
Other log providers are not covered, because each formats its own output.

**Revisit** if OpenTelemetry lets a processor change scopes, and then remove the logger provider; or if a service must
hide a secret in a query, which ASP.NET Core's instrumentation already hides in spans but not in logs.

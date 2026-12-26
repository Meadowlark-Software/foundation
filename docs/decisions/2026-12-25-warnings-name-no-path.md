# Warnings name a request's route, never its path

**Question.** The cross-site guard and the 503 handler logged the request's path, which wrote a private calendar feed's
token to every log provider. `SecretPaths` hides it only from what is exported, and `Web` does not know those paths. What
should the two warnings name instead?

**Choice.** The 503's warning names the endpoint's route pattern, or `(no route)` when there is none, since an unmatched
path can hold a secret too. The cross-site guard's names no path and no route.

**Reason.** The exception handler clears the endpoint but keeps it on `IExceptionHandlerFeature`, so the 503's route is
known. The guard runs before routing, so its is not, and each way to learn it costs more than it gives:

- Running the guard after routing would let an endpoint marked `ShortCircuit` run first, inside the routing step.
- Matching the path against the endpoints in the guard would be a second, approximate router, which could name the wrong
  route.
- A list of secret paths in `Web` would repeat `SecretPaths`, and a service that forgot it would still log the secret.
- Logging only the path's first segments would guess where the secret starts.

The path is not lost: ASP.NET Core puts it in the `RequestPath` scope of every record and in the request's trace, and
`SecretPaths` hides the secret in both when they are exported.

**Revisit** if ASP.NET Core can match a request to its endpoint without running it.

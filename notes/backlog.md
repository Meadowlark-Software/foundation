# Backlog

Things to add to Foundation, roughly in order. Remove an item when the change that delivers it is merged.

Items 1 and 2 come from moving Factor onto Web 0.1.0 on 2026-12-06, and item 3 from moving its tests onto
Web.Testing 0.1.0 the same day.

## Web

1. **`UseProblemAnswers` leaves a bare error from an `IExceptionHandler` without a body.** It runs the status code pages
   inside the exception handler, so a handler that sets only a status, such as Factor's 503 for a worker that did not
   answer, goes out empty, against the README's promise. Run the status code pages outside it, as Factor did, and test
   it with a handler of a consumer's own.
2. **The rate limits are too few for Factor, which replaces them.** Factor also needs a named limit for costly work,
   counted per person; a cap on how many of one client's requests are under way at once, so one client cannot hold
   every worker handler; a limit of its own on the client's files; and a 429 whose body says how many seconds to wait,
   which its client reads. It sets its own `RateLimiterOptions` after `AddWebDefaults`, which leaves the package's
   `sign-in` policy registered and unused. Add these, or let a service replace the limits outright.

## Web.Testing

3. **`LoopbackSite` does not check the registrations when it builds the site.** ASP.NET checks them, and scope use,
   only in `Development`, which an IDE sets and the command line does not, so a site in `Production`, the default,
   can pass with a missing service on one and fail on the other. Factor turns on `ValidateOnBuild` and
   `ValidateScopes` itself in `Register`. Turn them on in `LoopbackSite` in every environment.

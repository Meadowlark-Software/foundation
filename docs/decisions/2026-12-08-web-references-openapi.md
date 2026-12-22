# Web references Microsoft.AspNetCore.OpenApi

**Question.** The rate limits answer 429 with `Retry-After` and a problem, but the OpenAPI document said neither, so
each service wrote the same operation transformer to say so. The transformer needs `Microsoft.AspNetCore.OpenApi`, which
`Meadowlark.Foundation.Web` did not reference. Where should it live?

**Choice.** `Meadowlark.Foundation.Web` references `Microsoft.AspNetCore.OpenApi` and provides
`OpenApiOptions.AddTooManyRequestsDocumentation()` beside the rate limits whose answer it documents. NuGet passes the
reference on without its build files or source generator, so a consumer that does not call `AddOpenApi` itself gets only
the library.

The alternatives were a package of its own, such as `Web.OpenApi`, which would add a package to release, pin, and set up
on nuget.org for one transformer; and leaving the transformer in each service, which keeps it apart from the answer it
describes, so a change to the 429 would leave every copy wrong. `Web.SignIn` was kept apart from `Web` because a service
that signs no one in should not take the OpenID Connect handler; that does not hold here.

**Reason.** Every API commits its OpenAPI document (`csharp 27`), so every service that references `Web` already
references `Microsoft.AspNetCore.OpenApi`, as the templates, Quartermaster and Factor do; the reference costs them
nothing.

**Revisit** if a service that references `Web` must not take `Microsoft.AspNetCore.OpenApi`, such as one with no API of
its own; then move the OpenAPI parts into a package of their own.

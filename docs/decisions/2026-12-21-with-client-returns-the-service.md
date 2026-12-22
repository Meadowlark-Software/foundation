# WithClient returns the service

**Question.** `WithClient` extends a service's builder and returned the client's. A setting chained after it, or set on
a variable assigned from the chain, compiled and went to the client, which is not deployed, so the published service
silently lacked it. The repository template lost its allowed hosts and its data protection certificate that way. What
should it return, and how does a caller then reach the client?

**Choice.** It returns the service's builder, and an optional last parameter, `configureClient`, is given the client's.
The callback runs both when the app host runs and when it publishes, after the defaults and the options are applied.

The alternatives were:

- Keep returning the client's builder and call `WithClient` as a statement of its own. Nothing but a comment keeps the
  next caller from chaining.
- Put the callback on `ClientOptions`. That record is data, compared by value, which a delegate is not, and a caller
  with only a setting to add would have to make the options for it.
- Add an option for environment variables. The one app that uses the client's builder, Quartermaster, also gives its
  endpoint to another resource, which such an option would not serve.
- Run the callback only when the app host runs. Settings that change the client's build, such as its package manager,
  would then differ silently between a run and a publish.

**Reason.** An Aspire `With…` method returns the builder it extends, and those that add a companion resource, such as
`WithPgAdmin`, take a `configureContainer` callback for it. A setting chained after `WithClient` then goes to the
service, as a reader expects.

**Revisit** if callers mostly need the client's builder outside the callback, which would favor an `Add…` method that
returns the client.

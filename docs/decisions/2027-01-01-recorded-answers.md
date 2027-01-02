# The client's specs read answers that the API's tests record

**Question.** `@meadowlark-software/angular` reads what the Web packages answer: the session, error codes, field errors,
waits, and the cookie of a failed sign-in. Both sides wrote the names by hand, and each was tested only against its own
copy, so a rename on one side passed every test. What holds them equal?

**Options.**

1. **Generate the client's types from an OpenAPI document**, as an app does. A type gives the members of a body, but not an
   error's code, a header, a cookie, or an address. The sign-in endpoints are not in the document, because a browser opens
   them.
2. **Run the client against the API in a browser test.** It covers everything, but needs both toolchains and a browser in one
   job, and a failure says little about which name changed.
3. **Record the API's answers in files that both test suites read.**

**Choice.** Option 3. `ClientContractTests` in `Web.SignIn.Tests` starts the API and compares each answer with its file in
`angular/projects/angular/contract/`. If one differs, the test fails once and writes the new answer, as
`KeptOpenApiDocument` does. `contract.spec.ts` gives the client those answers, and `problems.spec.ts` holds `flushProblem`
to them, because an app's tests rely on it.

**Reason.** Each suite still runs with its own toolchain. A changed answer shows in review as a changed file, and the
client's spec fails until the client reads it.

**What it does not do.** It covers the answers that the client reads today. Code that reads a new one needs a recording of
it.

**Revisit** if the client comes to depend on a sequence of answers that a file cannot show, such as the redirects of a whole
sign-in.

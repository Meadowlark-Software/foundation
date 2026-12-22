# The template checks the API document its build wrote

**Question.** The repository template compared the committed OpenAPI document with the one the API's build writes in a
test of its own, while Factor and Quartermaster use `KeptOpenApiDocument`, which needed a running or built host. How
should the template use it?

**Choice.** `KeptOpenApiDocument.AssertBuiltAsync` compares the file the build wrote, and the template's
`Architecture.Tests` calls it, with a reference to `Web.Testing` but none to the API's host.

Making the host in the test and calling `AssertMadeAsync` was the alternative. The host's `Program` would need a test
project of its own to reference it, and settings to start with, to make a document the build has already made.

**Reason.** One class now decides what counts as a difference and writes the new document, whichever way it was made.

**Revisit** if the template gains a test project that hosts the whole API.

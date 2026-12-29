# Registration methods need no using

**Question.** Each package keeps its registration methods in its own `DependencyInjection` namespace, so an API host
started with a `using` for every package it calls. How does a host call them without those lines?

**Choice.** Each package with public registration methods packs a props file that adds their namespace as an implicit
`using`, where the project has implicit usings on. Only those namespaces are added, since a package's types can share a
name with a service's own.

Moving the methods to `Microsoft.Extensions.Hosting` and `Microsoft.Extensions.DependencyInjection`, which every host
already uses, was the alternative. It would break every consumer, put the namespaces at odds with their folders, which
the Build package checks (`IDE0130`), and use names that Microsoft asks other libraries to leave alone.

**Reason.** Nothing a consumer has written changes or stops compiling, and `<Using Remove="…" />` turns one off. The
.NET SDKs give their own namespaces the same way.

A project that gets a package only through another project still writes the `using`, because NuGet applies a package's
props only to direct references. Applying them to every project was rejected, as a service's contracts and tests would
get names they never asked for.

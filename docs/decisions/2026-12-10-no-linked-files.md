# Code two projects use lives in a project both reference, never in a linked file

**Question.** `AppHost.Azure` compiled in `AppHost`'s internal `ServiceDatabaseConventions` and `PublishTarget` as
linked source, and five test projects linked `test/RepositoryFiles.cs`, one of them `AppHost.Tests`' `Model.cs` too.
How should code more than one project needs be shared?

**Choice.**

- No project links a file from another. Code that several projects use is in a project they all reference.
- `ServiceDatabaseConventions` and `PublishTarget` are public in `AppHost`, which `AppHost.Azure` already references.
  `AppHost` 0.7.0 adds them, `AppHost.Azure` 0.4.1 needs that version, and the templates 0.7.4 take it.
- `RepositoryFiles` is in `test/Shared/Tests.Shared/` and `Model` in `test/Shared/AppHost.Tests.Shared/`, libraries
  only tests use. `test/Shared/` has a `Directory.Build.props` of its own, so they build without xUnit's runner and
  `test/Directory.Build.props` stays the copy the templates carry.

**Reason.** A linked file looks like the referencing project's own code but changes with another project, and no
solution view, dependency table, or reference says one depends on the other. A project reference shows both.
`ServiceDatabaseConventions` and `PublishTarget` were linked so that neither package would depend on the other's
internals. Making them public keeps that, at the cost of two small types consumers can now see. The other ways had worse
costs: a third package to release only for them; or `InternalsVisibleTo`, which fails at run time once the two packages'
versions drift apart.

**Revisit** if `AppHost`'s public surface should shrink back. In that case, a shared package is the next choice, never
the linked source again.

# Feedback on the shared agent rules

Rules found unclear, contradictory, missing or wrong for a library repository while working here. Each entry cites the
rule, says what happened, and suggests a change. To be taken back to `documents`, and removed once folded in there.

## `csharp 19`: a package's own fixed section, read from the host's configuration

**What happened.** `Meadowlark.Foundation.Hosting` switches jobs off from the `Jobs` section. Under the rule, only a
registration method on `IHostApplicationBuilder` could read it, so the package had `builder.AddJobSettings()`, and
`AddScheduledJob`, which is on `IServiceCollection` and is called from modules, registered the options with no binding.
A host that forgot the builder call ran every job its settings switched off, and nothing said so: empty settings pass
validation. Now the package's options factory reads the section from the `IConfiguration` the generic host registers
in the container, so registering a job is enough. That is a package reading configuration outside the composition
root, which the rule's letter forbids.

**Suggested change.** Let a package read a section whose name it fixes and documents from the host's `IConfiguration`
in the container, in its options factory, validated at startup, when making the composition root call for it would
leave a forgotten call silent. The composition root still decides what the section holds.

## `AGENTS 6` and `csharp 12`: a fact of the process that registration needs

**What happened.** The build that writes an API's OpenAPI document runs the API inside `GetDocument.Insider`, and the
packages must register differently there, before any container exists: `AddPostgresContext` must not demand a
connection string, and `AddScheduledJob` must not add the job's host. Nothing can be injected at that point, so
`Meadowlark.Foundation.Hosting` reads the entry assembly once, in a static `ApiDocumentBuild.IsRunning`, as EF Core's
own `EF.IsDesignTime` does for `dotnet ef`. Each registration method passes it to an internal overload, which the
tests call with either value. That is the environment read from an ambient static, and a static member that is not a
pure function, which the rules' letter forbids.

**Suggested change.** Allow one static, read-only fact of the process, read once in one place, for registration code
that must branch before a container exists, provided the branching code takes the fact as a parameter so tests can
give either value.

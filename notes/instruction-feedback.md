# Feedback on the shared agent rules

Rules found unclear, contradictory, missing or wrong for a library repository while working here. Each entry cites the
rule, says what happened, and suggests a change. To be taken back to `documents`, and removed once folded in there.

- **`csharp 13`, enforced by.** It names `MF0004`, which `Meadowlark.Foundation.Build` split into `MF0011` (a type's
  lines), `MF0012` (its methods), `MF0013` (a constructor's parameters) and `MF0014` (a method's lines), each with a
  threshold an `.editorconfig` section may set. Suggest the rule names the four, and says where a repository may
  change a limit, such as for its tests. A type that cannot be split yet now records its debt as a ceiling for its
  file, which `MF0015` makes come down as the code shrinks; suggest the rule prefers that to suppressing the limit.
- **`csharp 11`, behavior never from `new`.** An object that needs no service, only values the caller has, such as a patch
  over one address of one process, gained nothing from a factory interface but a class that took services to pass them
  on. Suggest the rule allows `new` for an object whose constructor takes no registered service, and inside the one
  named type whose job is to make it, which `RegistrationCheck` takes as a composer since 0.15.0.
- **`csharp 5`, "Register types, not lambdas".** A delegate, such as `CreateRemoteProcess` in
  `Meadowlark.Foundation.Processes.Windows`, has no implementation type, so a lambda is the only way to register one, and
  `RegistrationCheck` accepts it since 0.15.0. Suggest the rule allows a lambda for a delegate type.

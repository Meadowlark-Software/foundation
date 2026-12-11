# Feedback on the shared agent rules

Rules found unclear, contradictory, missing or wrong for a library repository while working here. Each entry cites the
rule, says what happened, and suggests a change. To be taken back to `documents`, and removed once folded in there.

- **`csharp 13`, enforced by.** It names `MF0004`, which `Meadowlark.Foundation.Build` split into `MF0011` (a type's
  lines), `MF0012` (its methods), `MF0013` (a constructor's parameters) and `MF0014` (a method's lines), each with a
  threshold an `.editorconfig` section may set. Suggest the rule names the four, and says where a repository may
  change a limit, such as for its tests. A type that cannot be split yet now records its debt as a ceiling for its
  file, which `MF0015` makes come down as the code shrinks; suggest the rule prefers that to suppressing the limit.

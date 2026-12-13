# Feedback on the shared agent rules

Rules found unclear, contradictory, missing or wrong for a library repository while working here. Each entry cites the
rule, says what happened, and suggests a change. To be taken back to `documents`, and removed once folded in there.

- **`csharp 13`, changing a limit.** The rule does not say that an `.editorconfig` section may set a limit, such as for a
  repository's tests, or that a type that cannot be split yet records its debt as a ceiling for its file, which `MF0015`
  makes come down, rather than suppressing the limit. Suggest it says both, once the 16 KiB budget has room.

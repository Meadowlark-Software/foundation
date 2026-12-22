# Feedback on the shared agent rules

Shared rules found to be unclear, contradictory, missing, or wrong for a library repository. Each entry cites the rule,
says what happened, and suggests a change. Take each entry back to `documents`, and remove it once it is resolved there.

- **`csharp 13`, changing a limit.** The rule does not say that an `.editorconfig` section can set a limit, such as
  for a repository's tests. Nor does it say that a type that cannot be split yet records its debt as a ceiling for its
  file, instead of suppressing the limit; `MF0015` then requires lowering the ceiling as the code shrinks. Suggestion:
  say both, once the 16 KiB budget has room.

# Backlog

Things to add to Foundation, roughly in order. Remove an item when the change that delivers it is merged.

- **`MF0006` checks what the three-parameter limit stands for**: report a call that passes more than three arguments
  to a positional record by position, and a positional record that System.Text.Json reads without
  `RespectRequiredConstructorParameters` or `[JsonRequired]`, instead of the declaration's count. `csharp 9` changes
  with it; Quartermaster overrides the rule until then (documents note `2026-12-07-rules-from-quartermaster.md`).
- **A stand-in for the console**, so a command-line tool can print its usage to stderr with `Console` banned;
  Quartermaster's game data tool logs it instead.
- **`RegistrationCheck` and types a factory makes**: a reader made by a factory for a path given at run time has no
  registration, so giving it an interface, as `csharp 8` asks, makes the check report it. Decide with `csharp 8` and
  `11` whether the check skips such types or the rule exempts them.
- **The slice template's reference post-actions look above the repository**: with a project file in a parent folder,
  such as the ones Rider leaves in the system temp folder, `dotnet new meadowlark-slice` cannot tell which project to
  add the references to, and `scripts/check-templates.sh`, which works in that temp folder, fails. Name the target
  project in each post-action.

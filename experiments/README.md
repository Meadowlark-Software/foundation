# Experiments

Projects for experimenting and learning. None is a package: nothing here is packed, released or used by a project
outside `experiments/`, and any of it may be rewritten or deleted without notice.

The shared rules and the analyzers still apply, since they cost little and keep the code readable, except these:

- The package rules (`packages 1` to `3`), and the README, `PublicAPI.*.txt` and changelog entry a package needs.
- `csharp 3`: an experiment may set `LangVersion` to `preview` in its own project file, without naming the feature.
- `AGENTS 11`: a choice inside an experiment needs no decision record; its README says what was learned.
- `AGENTS 19`'s end-to-end check of a package, and `csharp 5` and `11` on how instances are made and registered.

An experiment that becomes a package moves to `src/` and meets every rule then. One that becomes an app moves to a
repository of its own. No experiment is here now.

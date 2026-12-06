# Backlog

Things to add to Foundation, roughly in order. Remove an item when the change that delivers it is merged.

Items 1 to 10 come from Factor's upgrade to Build 0.4.0, Architecture 0.5.0 and Platform 0.1.1 on 2026-12-05, and from
its earlier conversion entries that those releases left open.

## Build

7. **`MF0005` reports comments that cite a plan or a `docs/` file.** It catches `AGENTS.md rule N` now. Factor still
   has about 760 comments that cite plans and docs, which go stale as those files move.
9. **`MF0003` finds `!` in local functions, and allows a deserialized request body passed on to code that validates
   it.** It misses some `!` in local functions. In the second case the `!` is the honest statement.

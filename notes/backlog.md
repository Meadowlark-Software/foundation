# Backlog

Things to add to Foundation, roughly in order. Remove an item when the change that delivers it is merged.

Items 1 to 13 come from Factor's upgrade to Build 0.4.0, Architecture 0.5.0 and Platform 0.1.1 on 2026-12-05, and from
its earlier conversion entries that those releases left open.

## Architecture

1. **`DependencyTableCheck` reads every name in a row's first cell.** It reads only the first today: in Factor,
   `` `Messaging`, `Shared` | none `` checked `Messaging` and reported `Shared` as missing from the table. Factor needed
   a separate row for each project. Accept several names, or report the names it ignores.
2. **A references cell whose words name no project is reported, unless it says "none".** Factor's "anything" and "any
   slice's contracts" silently allowed nothing. The opposite also happens: every backticked name counts, so a trailing
   "; `NeoEsi.Services` also `NeoEsi.OpenApi.Generated`" let every `X.Services` project reference the generated client.
   The README should say that an exception to a pattern row needs its own exact row.
3. **A row can add to the pattern row its project matches.** An exact row must now repeat all of its pattern row's
   references to add one. In Factor that took `NeoEsi.Services` and `Persistence.Migrations.Host` rows, and the
   checkable table grew from 6 rows to 11. It pushed `AGENTS.md` 104 bytes past its 6 KiB budget, so Factor moved
   the table to `docs/`. A row that only adds ("also `X`") would keep such a table short enough for `AGENTS.md`.
4. **The README's example table covers every project.** Every project must match a row, test projects included. Factor
   needed `*Test*` and a final `*` row for the projects it never restricted. Show both in the example.

## Platform

5. **The README says `Forward` needs the implementation registered by its own type.** A forward to an interface is not
   possible, so Factor's `IItemPrices` forward to `IProductionInputs` became `BusProductionInputs` registered by type
   and forwarded twice.

## Build

6. **CA1062 is off, CA1848 and CA1873 are suggestions, and CA1716 is off.** CA1062 contradicts `csharp 14`, which
   trusts the nullable annotations. CA1848 and CA1873 ask for the `LoggerMessage` ceremony. CA1716 guards Visual Basic
   keywords. Factor turns off all four as an override.
7. **`MF0004`'s 20-method limit does not count tests.** One test per behavior makes a class of 40 tests clear, not too
   large. Factor carries 81 test files as debt meanwhile.
8. **`MF0005` reports comments that cite a plan or a `docs/` file.** It catches `AGENTS.md rule N` now. Factor still
   has about 760 comments that cite plans and docs, which go stale as those files move.
9. **`MF0001` does not read a one-letter word before a code as an abbreviation.** It flagged `AP2Factory` ("a P2
   factory"), where "A" is the article before "P2".
10. **`MF0003` finds `!` in local functions, and allows a deserialized request body passed on to code that
    validates it.** It misses some `!` in local functions. In the second case the `!` is the honest statement.

## Angular config

11. **`max-lines` 300 skips specs.** `angular 7` sets the limit for components, yet 31 of Factor's 38 long files are
    specs.
12. **A shared rule names `strict-boolean-expressions`, and decides whether strings and numbers are allowed.** The
    config turns it on, but no `angular` rule names it, and its defaults still allow plain strings and numbers in
    conditions, so it catches less than its name says.
13. **Prettier's `printWidth` is 160, if Factor's trial reads well.** Factor has used 160 since 2026-12-05. The reflow
    made 391 client files about 3,650 lines shorter and brought four files under `max-lines`. If it holds, raise the
    shared width and say in `csharp` that C# lines may run as long.

# Commands references Platform

**Question.** `Commands` gave its commands an `OutputContext`, a pair of writers for output and errors, and referenced no
project. `Platform` already has `IConsole`, with the same two writers, the input, and whether each is redirected. Should a
command-line tool have both?

**Choice.** `Commands` references `Platform`, and `CommandRunner` and `CommandContext` take an `IConsole`.
`OutputContext` is gone.

The alternatives were to keep `OutputContext` apart, which leaves `Commands` free of other projects but gives a service
two ways to write to the same stream; and to make an `OutputContext` from an `IConsole`, which keeps both.

**Reason.** The Build package bans `System.Console` and says to inject an `IConsole`, so `new OutputContext(Console.Out,
Console.Error)`, the package's own example, did not build in a repository that follows the rules. `Platform` depends on
no project and no package, so the reference costs a consumer one small assembly.

**Revisit** if `Platform` gains a dependency a command-line tool should not carry.

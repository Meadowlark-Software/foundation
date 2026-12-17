# Meadowlark.Foundation.Commands

Command-line tools built from command definitions, on `System.CommandLine`. Each command declares its arguments and
options, registers the services it needs, and runs in its own container, so no command depends by accident on another's
services or pays for them.

```csharp
return await CommandRunner.RunAsync(
    args,
    [new GreetCommand()],
    "Greets people.",
    new ProcessConsole(),
    CancellationToken.None);

internal sealed class GreetCommand : ICommandDefinition
{
    private readonly Argument<string> _who = Arguments.Create<string>("who", "Who to greet.");

    public string Name => "greet";

    public string Description => "Greets someone by name.";

    public IReadOnlyList<Argument> GetArguments() => [_who];

    public void Register(IServiceCollection services) => services.AddSingleton<Greeter>();

    public async Task<int> Execute(CommandContext context, CancellationToken cancellationToken)
    {
        var greeting = context.Services.GetRequiredService<Greeter>().Greet(context.ParseResult.GetRequiredValue(_who));
        await context.Console.Out.WriteLineAsync(greeting.AsMemory(), cancellationToken);

        return StandardExitCodes.Ok;
    }
}
```

## Commands

`GetOptions` and `GetSubCommands` add options and nested commands. A command with sub-commands only groups them: naming
it alone is a usage error.

The other `RunAsync` overload takes one definition as the root, for a tool that does one thing. That root can have
sub-commands and still runs when none is named.

## Arguments

`Arguments.Create` creates a required argument or one with a default, and `Arguments.Optional` one that is `null` when
omitted.

## Exit codes

`RunAsync` returns the command's exit code, or `StandardExitCodes.Usage` (64) if the command line does not parse, where
`System.CommandLine` returns 1.

## Console

Commands, help, and parse errors write to the `IConsole` from `Meadowlark.Foundation.Platform`, and commands read input
from it. It is also registered in the command's container, so a service can take it. Pass `ProcessConsole` in a tool,
and `InMemoryConsole` from `Meadowlark.Foundation.Platform.Testing` in a test.

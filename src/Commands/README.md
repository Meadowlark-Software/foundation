# Meadowlark.Foundation.Commands

Command-line tools built from command definitions, on `System.CommandLine`. Each command names its arguments and
options, registers the services it needs and runs in a container of its own, so a command cannot work by accident on a
service another one registered, and none pays for another's.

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

- `GetOptions` and `GetSubCommands` add options and nested commands. A command with sub-commands only groups them:
  named alone, it is a usage error.
- The other `RunAsync` overload takes one definition as the root, for a tool that does one thing; that root may have
  sub-commands and still run when none is named.
- `Arguments.Create` makes a required argument or one with a default, and `Arguments.Optional` one that is null when
  omitted.
- `RunAsync` returns the command's exit code, or `StandardExitCodes.Usage` (64) for a command line that does not parse,
  where `System.CommandLine` returns 1.
- The `IConsole` from `Meadowlark.Foundation.Platform` is where the command, help and parse errors are written, and
  where a command reads its input. It is in the command's container too, so a service can take it: `ProcessConsole` is
  the process's own, and a test passes `InMemoryConsole` from `Meadowlark.Foundation.Platform.Testing`.

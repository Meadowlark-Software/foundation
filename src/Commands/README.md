# Meadowlark.Foundation.Commands

Command-line tools built from command definitions on `System.CommandLine`, where each command registers its own
services and runs in its own container.

```csharp
return await CommandRunner.RunAsync(
    args, [new GreetCommand()], "Greets people.", new ProcessConsole(), CancellationToken.None);
```

## Commands

A command implements `ICommandDefinition`, which defines its name, arguments, options, and services, and the code that
runs it. `GetSubCommands` nests commands. For a tool that does one thing, use the `RunAsync` overload that takes one
definition, which becomes the root.

```csharp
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

`Arguments` creates required, defaulted, and optional positional arguments. `StandardExitCodes` holds the codes every
tool shares, and `RunAsync` returns `StandardExitCodes.Usage` when the command line cannot be parsed.

## Console

Commands, help, and parse errors use the `IConsole` from `Meadowlark.Foundation.Platform`. Pass `ProcessConsole` in a
tool, and `InMemoryConsole` from `Meadowlark.Foundation.Platform.Testing` in a test.

```csharp
var console = new InMemoryConsole();
var exitCode = await CommandRunner.RunAsync(["greet", "Ada"], [new GreetCommand()], "Greets people.", console, token);
```

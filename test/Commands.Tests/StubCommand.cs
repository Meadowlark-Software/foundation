using System.CommandLine;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Commands.Tests;

/// <summary>A command that records whether it registered its services and what it ran with.</summary>
internal sealed class StubCommand(string name) : ICommandDefinition
{
    public string Name => name;

    public string Description => $"The {name} command.";

    public IReadOnlyList<Argument> Arguments { get; init; } = [];

    public IReadOnlyList<Option> Options { get; init; } = [];

    public IReadOnlyList<ICommandDefinition> SubCommands { get; init; } = [];

    public int ExitCode { get; init; }

    public bool Registered { get; private set; }

    public bool Ran { get; private set; }

    public CancellationToken RanWith { get; private set; }

    /// <summary>Registers more services than the greeting.</summary>
    public Action<IServiceCollection> OnRegister { get; init; } = _ => { };

    /// <summary>Called while the command runs, when its services can still be resolved.</summary>
    public Action<CommandContext> OnExecute { get; init; } = _ => { };

    public IReadOnlyList<Argument> GetArguments() => Arguments;

    public IReadOnlyList<Option> GetOptions() => Options;

    public IReadOnlyList<ICommandDefinition> GetSubCommands() => SubCommands;

    public void Register(IServiceCollection services)
    {
        Registered = true;
        services.AddSingleton(new Greeting($"hello from {name}"));
        OnRegister(services);
    }

    public Task<int> Execute(CommandContext context, CancellationToken cancellationToken)
    {
        Ran = true;
        RanWith = cancellationToken;
        OnExecute(context);

        return Task.FromResult(ExitCode);
    }

    internal sealed record Greeting(string Text);
}

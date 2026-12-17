using System.CommandLine;
using Meadowlark.Foundation.Platform;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Commands;

/// <summary>Provides methods that run a command-line tool built from <see cref="ICommandDefinition"/> instances.</summary>
/// <remarks>
/// Only the command that runs registers its services, in its own container, so no command can depend by accident on a
/// service another command registers.
/// </remarks>
public static class CommandRunner
{
    /// <summary>Runs a tool whose commands are below a root that does nothing itself.</summary>
    /// <param name="args">The command-line arguments, without the executable's name.</param>
    /// <param name="definitions">The tool's commands.</param>
    /// <param name="rootDescription">The tool's description, shown in <c>--help</c>.</param>
    /// <param name="console">The console that commands, help, and parse errors write to, and that commands read input from.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>
    /// A task whose result is the command's exit code, or <see cref="StandardExitCodes.Usage"/> if the command line does not
    /// parse.
    /// </returns>
    public static Task<int> RunAsync(
        string[] args,
        IReadOnlyList<ICommandDefinition> definitions,
        string rootDescription,
        IConsole console,
        CancellationToken cancellationToken)
    {
        var root = new RootCommand(rootDescription);

        AddSubCommands(root, definitions, console);

        return InvokeAsync(root, args, console, cancellationToken);
    }

    /// <summary>Runs a tool whose root is itself a command, which can also have sub-commands.</summary>
    /// <param name="args">The command-line arguments, without the executable's name.</param>
    /// <param name="rootDefinition">The root command. Its <see cref="ICommandDefinition.Name"/> is not used.</param>
    /// <param name="console">The console that commands, help, and parse errors write to, and that commands read input from.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>
    /// A task whose result is the command's exit code, or <see cref="StandardExitCodes.Usage"/> if the command line does not
    /// parse.
    /// </returns>
    /// <remarks>The root runs when no sub-command is named; otherwise the named sub-command runs instead.</remarks>
    public static Task<int> RunAsync(
        string[] args,
        ICommandDefinition rootDefinition,
        IConsole console,
        CancellationToken cancellationToken)
    {
        var root = new RootCommand(rootDefinition.Description);

        Bind(root, rootDefinition, console);
        SetAction(root, rootDefinition, console);

        return InvokeAsync(root, args, console, cancellationToken);
    }

    private static async Task<int> InvokeAsync(
        RootCommand root,
        string[] args,
        IConsole console,
        CancellationToken cancellationToken)
    {
        var parseResult = root.Parse(args);
        var exitCode = await parseResult
            .InvokeAsync(new InvocationConfiguration { Output = console.Out, Error = console.Error }, cancellationToken)
            .ConfigureAwait(false);

        // System.CommandLine's parse-error action returns 1, which means "environment problem" here; bad usage is EX_USAGE (64).
        return parseResult.Errors.Count > 0 ? StandardExitCodes.Usage : exitCode;
    }

    private static void AddSubCommands(Command parent, IReadOnlyList<ICommandDefinition> definitions, IConsole console)
    {
        foreach (var definition in definitions)
        {
            var command = new Command(definition.Name, definition.Description);

            Bind(command, definition, console);

            // A command with sub-commands only groups them, so naming it alone is a usage error.
            if (command.Subcommands.Count == 0)
            {
                SetAction(command, definition, console);
            }

            parent.Subcommands.Add(command);
        }
    }

    private static void Bind(Command command, ICommandDefinition definition, IConsole console)
    {
        foreach (var argument in definition.GetArguments())
        {
            command.Arguments.Add(argument);
        }

        foreach (var option in definition.GetOptions())
        {
            command.Options.Add(option);
        }

        AddSubCommands(command, definition.GetSubCommands(), console);
    }

    private static void SetAction(Command command, ICommandDefinition definition, IConsole console) =>
        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var services = new ServiceCollection();

            definition.Register(services);

            // Last, so it is the console even when the command registers the platform services.
            services.AddSingleton(console);

            await using var provider = services.BuildServiceProvider();

            return await definition
                .Execute(new CommandContext(provider, parseResult, console), cancellationToken)
                .ConfigureAwait(false);
        });
}

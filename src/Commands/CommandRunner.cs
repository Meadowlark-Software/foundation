using System.CommandLine;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Commands;

/// <summary>Runs a tool whose command line is built from <see cref="ICommandDefinition"/> instances.</summary>
/// <remarks>
/// Only the command that runs registers its services, in a container of its own, so none works by accident on a service
/// another one declared.
/// </remarks>
public static class CommandRunner
{
    /// <summary>Runs a tool whose commands hang below a root that does nothing itself.</summary>
    /// <param name="args">The command line, without the executable's name.</param>
    /// <param name="definitions">The commands the tool offers.</param>
    /// <param name="rootDescription">What the tool does, shown in <c>--help</c>.</param>
    /// <param name="output">Where commands, help and parse errors are written.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The command's exit code, or <see cref="StandardExitCodes.Usage"/> for a command line that does not parse.</returns>
    public static Task<int> RunAsync(
        string[] args,
        IReadOnlyList<ICommandDefinition> definitions,
        string rootDescription,
        OutputContext output,
        CancellationToken cancellationToken)
    {
        var root = new RootCommand(rootDescription);

        AddSubCommands(root, definitions, output);

        return InvokeAsync(root, args, output, cancellationToken);
    }

    /// <summary>Runs a tool whose root is itself a command and may also carry sub-commands.</summary>
    /// <param name="args">The command line, without the executable's name.</param>
    /// <param name="rootDefinition">The root command; its name is not used.</param>
    /// <param name="output">Where commands, help and parse errors are written.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The command's exit code, or <see cref="StandardExitCodes.Usage"/> for a command line that does not parse.</returns>
    /// <remarks>The root runs when no sub-command is named; a named sub-command runs instead of it.</remarks>
    public static Task<int> RunAsync(
        string[] args,
        ICommandDefinition rootDefinition,
        OutputContext output,
        CancellationToken cancellationToken)
    {
        var root = new RootCommand(rootDefinition.Description);

        Bind(root, rootDefinition, output);
        SetAction(root, rootDefinition, output);

        return InvokeAsync(root, args, output, cancellationToken);
    }

    private static async Task<int> InvokeAsync(
        RootCommand root,
        string[] args,
        OutputContext output,
        CancellationToken cancellationToken)
    {
        var parseResult = root.Parse(args);
        var exitCode = await parseResult
            .InvokeAsync(new InvocationConfiguration { Output = output.Out, Error = output.Error }, cancellationToken)
            .ConfigureAwait(false);

        // System.CommandLine's parse-error action returns 1, which means "environment problem" here; bad usage is EX_USAGE (64).
        return parseResult.Errors.Count > 0 ? StandardExitCodes.Usage : exitCode;
    }

    private static void AddSubCommands(Command parent, IReadOnlyList<ICommandDefinition> definitions, OutputContext output)
    {
        foreach (var definition in definitions)
        {
            var command = new Command(definition.Name, definition.Description);

            Bind(command, definition, output);

            // A command with sub-commands only groups them, so naming it alone is a usage error.
            if (command.Subcommands.Count == 0)
            {
                SetAction(command, definition, output);
            }

            parent.Subcommands.Add(command);
        }
    }

    private static void Bind(Command command, ICommandDefinition definition, OutputContext output)
    {
        foreach (var argument in definition.GetArguments())
        {
            command.Arguments.Add(argument);
        }

        foreach (var option in definition.GetOptions())
        {
            command.Options.Add(option);
        }

        AddSubCommands(command, definition.GetSubCommands(), output);
    }

    private static void SetAction(Command command, ICommandDefinition definition, OutputContext output) =>
        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var services = new ServiceCollection();

            definition.Register(services);
            services.AddSingleton(output);

            await using var provider = services.BuildServiceProvider();

            return await definition
                .Execute(new CommandContext(provider, parseResult, output), cancellationToken)
                .ConfigureAwait(false);
        });
}

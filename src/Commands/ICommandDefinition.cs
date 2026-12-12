using System.CommandLine;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Commands;

/// <summary>
/// Defines a command: its arguments, options and sub-commands, the services it needs, and the code that runs it.
/// </summary>
public interface ICommandDefinition
{
    /// <summary>The verb that selects this command, e.g. <c>record</c>.</summary>
    string Name { get; }

    /// <summary>One line shown in <c>--help</c>.</summary>
    string Description { get; }

    /// <summary>The positional arguments, in the order they are given.</summary>
    IReadOnlyList<Argument> GetArguments() => [];

    /// <summary>The options.</summary>
    IReadOnlyList<Option> GetOptions() => [];

    /// <summary>The commands nested under this one.</summary>
    IReadOnlyList<ICommandDefinition> GetSubCommands() => [];

    /// <summary>Adds the services this command needs to the container it runs with.</summary>
    /// <remarks>Called only for the command that runs, so no other command pays for what this one registers.</remarks>
    void Register(IServiceCollection services)
    {
    }

    /// <summary>Runs the command.</summary>
    /// <returns>The exit code.</returns>
    /// <remarks>
    /// A command with sub-commands only groups them and is not run, unless it is the root. This default is therefore
    /// reached only when a command that runs does not implement it: exiting 0 would report a command that did nothing
    /// as a success.
    /// </remarks>
    /// <exception cref="NotImplementedException">The definition does not implement this.</exception>
    Task<int> Execute(CommandContext context, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"Command '{Name}' ({GetType().FullName}) does not implement {nameof(Execute)}.");
}

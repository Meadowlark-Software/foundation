using System.CommandLine;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Commands;

/// <summary>Defines a command: its arguments, options, sub-commands, services, and the code that runs it.</summary>
public interface ICommandDefinition
{
    /// <summary>Gets the name that selects the command, such as <c>record</c>.</summary>
    string Name { get; }

    /// <summary>Gets the one-line description shown in <c>--help</c>.</summary>
    string Description { get; }

    /// <summary>Gets the command's positional arguments, in order.</summary>
    /// <returns>The arguments. The default implementation returns none.</returns>
    IReadOnlyList<Argument> GetArguments() => [];

    /// <summary>Gets the command's options.</summary>
    /// <returns>The options. The default implementation returns none.</returns>
    IReadOnlyList<Option> GetOptions() => [];

    /// <summary>Gets the commands nested under this command.</summary>
    /// <returns>The sub-commands. The default implementation returns none.</returns>
    /// <remarks>A command with sub-commands only groups them, unless it is the root: naming it alone is a usage error.</remarks>
    IReadOnlyList<ICommandDefinition> GetSubCommands() => [];

    /// <summary>Registers the services the command needs in the container it runs with.</summary>
    /// <param name="services">The service collection to add to.</param>
    /// <remarks>
    /// This method is called only for the command that runs. The console the tool runs with is registered after it as
    /// <see cref="Meadowlark.Foundation.Platform.IConsole"/>, so a service can take it, and it replaces any console the
    /// command registers.
    /// </remarks>
    void Register(IServiceCollection services)
    {
    }

    /// <summary>Runs the command.</summary>
    /// <param name="context">The context the command runs in.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the exit code.</returns>
    /// <exception cref="NotImplementedException">The definition does not override this method.</exception>
    /// <remarks>
    /// A command with sub-commands that is not the root is never run, so it need not override this method. The default
    /// throws rather than return 0, which would report a command that did nothing as a success.
    /// </remarks>
    Task<int> Execute(CommandContext context, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"Command '{Name}' ({GetType().FullName}) does not implement {nameof(Execute)}.");
}

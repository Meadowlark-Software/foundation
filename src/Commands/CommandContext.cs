using System.CommandLine;
using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Commands;

/// <summary>Represents the context a command runs in.</summary>
/// <param name="Services">The service provider built from the services the command registered.</param>
/// <param name="ParseResult">The parsed command line, from which the command reads its arguments and options.</param>
/// <param name="Console">The console the command writes to and reads input from.</param>
public sealed record CommandContext(IServiceProvider Services, ParseResult ParseResult, IConsole Console);

using System.CommandLine;

namespace Meadowlark.Foundation.Commands;

/// <summary>What a command is given when it runs.</summary>
/// <param name="Services">The container built from what the command registered.</param>
/// <param name="ParseResult">The parsed command line, which the command reads its arguments and options from.</param>
/// <param name="Output">Where the command writes.</param>
public sealed record CommandContext(IServiceProvider Services, ParseResult ParseResult, OutputContext Output);

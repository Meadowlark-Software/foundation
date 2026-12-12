namespace Meadowlark.Foundation.Commands;

/// <summary>Where a command writes, so a handler does not reach for the process's standard streams.</summary>
/// <param name="Out">Where results and help go.</param>
/// <param name="Error">Where errors go.</param>
public sealed record OutputContext(TextWriter Out, TextWriter Error);

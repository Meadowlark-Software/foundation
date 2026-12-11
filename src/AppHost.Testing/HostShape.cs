namespace Meadowlark.Foundation.AppHost.Testing;

/// <summary>What <c>ProjectHost</c> knows of a host before running it: its name, for messages, and whether it is a web host.</summary>
/// <param name="Name">The host's assembly name.</param>
/// <param name="WebHost">Whether the host is built with <c>WebApplication</c>, which also reads <c>ASPNETCORE_</c> variables without the prefix.</param>
internal sealed record HostShape(string Name, bool WebHost);

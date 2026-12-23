namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>Fills the cup from a jar, if that has enough.</summary>
public sealed record Draw(JarId From, int Coins);

public sealed record Look : IQuestion<CupState>;

[WireProtocol<string>("cups")]
public union CupMessage(Draw, Look);

public sealed record CupState(int Coins, int Refused);

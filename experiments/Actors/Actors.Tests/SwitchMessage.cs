namespace Meadowlark.Foundation.Actors.Tests;

public sealed record Flip;

public sealed record IsOn : IQuestion<bool>;

[WireProtocol<string>("switches")]
public union SwitchMessage(Flip, IsOn);

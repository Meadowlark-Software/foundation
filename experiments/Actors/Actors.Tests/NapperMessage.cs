namespace Meadowlark.Foundation.Actors.Tests;

public sealed record Nudge;

/// <summary>Nudges the actor itself after a delay.</summary>
public sealed record NudgeLater(int Milliseconds);

/// <summary>Runs work that takes a while, and then nudges the actor itself.</summary>
public sealed record NudgeAfterWork(int Milliseconds);

public sealed record StartChild;

public sealed record GetNudges : IQuestion<int>;

[WireProtocol<string>("nappers")]
public union NapperMessage(Nudge, NudgeAfterWork, GetNudges);

[WireProtocol<string>("dozers")]
public union DozerMessage(Nudge, NudgeLater, StartChild);

public sealed record NapperState(int Nudges);

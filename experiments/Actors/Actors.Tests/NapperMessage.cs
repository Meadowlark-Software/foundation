namespace Meadowlark.Foundation.Actors.Tests;

public sealed record Nudge;

/// <summary>Nudges the actor itself after a delay.</summary>
public sealed record NudgeLater(int Milliseconds);

public sealed record StartChild;

public sealed record GetNudges(IReplyTo<int> ReplyTo);

[WireProtocol("nappers")]
public union NapperMessage(Nudge, NudgeLater, StartChild, GetNudges);

public sealed record NapperState(int Nudges);

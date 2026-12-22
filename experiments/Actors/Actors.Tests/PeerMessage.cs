namespace Meadowlark.Foundation.Actors.Tests;

public sealed record GetScore : IQuestion<int>;

/// <summary>Adds another peer's score to this one's, asking for it beside the actor.</summary>
public sealed record AddScoreOf(IActorRef<PeerMessage> Other) : IRequest<int>;

/// <summary>The same, but waits for it in the handler, once <paramref name="Both"/> says the other is waiting too.</summary>
public sealed record WaitForScoreOf(IActorRef<PeerMessage> Other, Barrier Both) : IRequest<int>;

public union PeerMessage(GetScore, AddScoreOf, WaitForScoreOf);

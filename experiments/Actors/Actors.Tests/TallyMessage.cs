namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Adds to the tally, or fails after that if it is 13.</summary>
public sealed record Add(int Count) : IRequest<int>;

/// <summary>Adds one, once the test lets it.</summary>
public sealed record AddSlowly;

public sealed record GetTally : IQuestion<int>;

/// <summary>Has the tally be reminded to add.</summary>
public sealed record AddIn(int Count, int Minutes, bool ThenFail);

/// <summary>Withdraws that.</summary>
public sealed record DoNotAdd(int Count);

[WireProtocol<string>("tallies")]
public union TallyMessage(Add, AddSlowly, GetTally, AddIn, DoNotAdd);

public sealed record TallyState(int Total);

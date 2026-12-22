namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Answered only once the gate opens.</summary>
public sealed record Pass : IRequest<string>;

/// <summary>Opens the gate, and says how many were waiting.</summary>
public sealed record Open : IRequest<int>;

public union GateMessage(Pass, Open);

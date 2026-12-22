namespace Meadowlark.Foundation.Actors.Testing.Tests;

public sealed record Put(int Coins);

/// <summary>Puts coins in once some work is done.</summary>
public sealed record PutLater(int Coins);

/// <summary>Moves coins to another jar.</summary>
public sealed record Pour(string To, int Coins);

public sealed record Count : IRequest<int>;

/// <summary>Has another jar answer.</summary>
public sealed record CountOf(string Other) : IRequest<int>;

[WireProtocol("jars")]
public union JarMessage(Put, PutLater, Pour, Count, CountOf);

public sealed record JarState(int Coins);

namespace Meadowlark.Foundation.Actors.Testing.Tests;

public readonly record struct JarId(string Name);

public sealed record Put(int Coins);

/// <summary>Puts coins in once some work is done.</summary>
public sealed record PutLater(int Coins);

/// <summary>Moves coins to another jar.</summary>
public sealed record Pour(JarId To, int Coins);

public sealed record Count : IQuestion<int>;

/// <summary>Has another jar answer.</summary>
public sealed record CountOf(JarId Other) : IRequest<int>;

/// <summary>Takes coins out, if there are enough, and replies whether there were.</summary>
public sealed record Take(int Coins) : IRequest<bool>;

[WireProtocol<JarId>("jars")]
public union JarMessage(Put, PutLater, Pour, Count, CountOf, Take);

public sealed record JarState(int Coins);

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Runs work, then fails if asked to.</summary>
public sealed record StartWork(Func<CancellationToken, Task<int>> Work, bool TellFailure, bool ThenFail);

public sealed record WorkDone(int Result);

public sealed record WorkFailed(string Problem);

public sealed record GetResults : IQuestion<IReadOnlyList<string>>;

public union WorkerMessage(StartWork, WorkDone, WorkFailed, GetResults);

public sealed record WorkerState(IReadOnlyList<string> Results);

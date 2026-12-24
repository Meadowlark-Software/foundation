namespace Meadowlark.Foundation.Actors.Web.Tests;

public sealed record Visit(bool IsBad);

public sealed record GetVisits : IQuestion<int>;

[WireProtocol<string>("visits")]
public union VisitsMessage(Visit, GetVisits);

public sealed record VisitsState(int Count);

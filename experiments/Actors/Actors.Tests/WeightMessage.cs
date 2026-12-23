namespace Meadowlark.Foundation.Actors.Tests;

public sealed record GetWeights : IQuestion<string>;

[Projection<string>("weights")]
public union WeightMessage(GetWeights);

/// <param name="Counts">Each count in the order it was given, with a space after it.</param>
public sealed record WeightState(string Counts);

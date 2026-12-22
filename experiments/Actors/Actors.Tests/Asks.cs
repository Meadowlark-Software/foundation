namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Asks that a test expects to be answered.</summary>
/// <remarks>Static: helpers over an actor's address.</remarks>
internal static class Asks
{
    public static async Task<int> CountAsync(this IActorRef<CounterMessage> counter) =>
        (await counter.GetCountAsync(TestContext.Current.CancellationToken)).Require();
}

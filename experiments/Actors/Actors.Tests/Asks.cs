namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Asks that a test expects to be answered.</summary>
/// <remarks>Static: pure helpers over the actor's address.</remarks>
internal static class Asks
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    public static async Task<TReply> AnsweredAsync<TMessage, TReply>(
        this IActorRef<TMessage> actor, Func<IReplyTo<TReply>, TMessage> request)
    {
        var outcome = await actor.Ask(request, Patience, TestContext.Current.CancellationToken);
        return Assert.IsType<AskOutcome<TReply>.Replied>(outcome).Value;
    }

    public static Task<int> CountAsync(this IActorRef<CounterMessage> counter) =>
        counter.AnsweredAsync<CounterMessage, int>(reply => new GetCount(reply));
}

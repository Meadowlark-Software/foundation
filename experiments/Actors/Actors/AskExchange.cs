namespace Meadowlark.Foundation.Actors;

/// <summary>An ask, which is a tell and a wait for its reply, the same for an actor here or in another process.</summary>
/// <remarks>Static: it holds nothing between asks.</remarks>
internal static class AskExchange
{
    public static async ValueTask<AskOutcome<TReply>> RunAsync<TMessage, TReply>(
        TMessage request,
        Func<LocalReplyTo<TReply>, CancellationToken, ValueTask<TellOutcome>> tell,
        TimeSpan timeout,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        Request.Expect<TMessage, TReply>(request);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);

        using var deadline = new CancellationTokenSource(timeout, time);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        var ask = new PendingAsk<TReply>();
        try
        {
            var told = await tell(new LocalReplyTo<TReply>(ask), wait.Token).ConfigureAwait(false);
            return told is TellOutcome.Accepted
                ? await ask.Outcome.WaitAsync(wait.Token).ConfigureAwait(false)
                : new AskOutcome<TReply>.NotAccepted(told);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return new AskOutcome<TReply>.TimedOut();
        }
        finally
        {
            ask.End();
        }
    }
}

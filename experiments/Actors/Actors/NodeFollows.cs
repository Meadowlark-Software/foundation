using System.Runtime.CompilerServices;

namespace Meadowlark.Foundation.Actors;

/// <summary>Follows actors for whoever asks this node to, wherever each lives.</summary>
/// <remarks>
/// A question is asked again as soon as it is answered, with what stands for that answer, and the actor keeps it until its
/// answer is another. Now and then it is asked plainly, which finds out whether the actor is still there.
/// </remarks>
internal sealed class NodeFollows
{
    // An actor whose node is lost is found again after at most this.
    private static readonly TimeSpan Hold = TimeSpan.FromSeconds(10);

    // Between askings that the actor cannot keep, as a third one answers in its place.
    private static readonly TimeSpan BetweenRepeats = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan LongestDelay = TimeSpan.FromSeconds(5);

    private readonly NodeLink _link;

    public NodeFollows(NodeLink link)
    {
        _link = link;
    }

    public IAsyncEnumerable<TReply> Follow<TMessage, TReply>(IKeyedRef<TMessage> actor, TMessage question, CancellationToken cancellationToken)
    {
        Request.Expect<TMessage, TReply>(question);
        return Request.CaseOf(question) is IQuestion<TReply>
            ? FollowAsync<TMessage, TReply>(actor, question, cancellationToken)
            : throw new ArgumentException($"Only a question can be followed, as it is asked many times, but was given {Request.CaseOf(question)}, which is no {nameof(IQuestion<>)}.", nameof(question));
    }

    private async IAsyncEnumerable<TReply> FollowAsync<TMessage, TReply>(IKeyedRef<TMessage> actor, TMessage question, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // Not null, as the question is of the kind and has that reply.
        var wire = actor.Kind.Replies.WireOf<TReply>()!;
        string? last = null;
        var isHeld = false;
        var failures = 0;
        while (true)
        {
            var outcome = await actor.AskAsync<TReply>(
                question, isHeld ? new KnownReply(last!, Hold) : null, isHeld ? Hold : _link.Options.ReplyTimeout, cancellationToken).ConfigureAwait(false); // Not null, as nothing is held before the first answer.
            if (outcome is AskOutcome<TReply>.Replied { Value: var reply })
            {
                failures = 0;
                var hash = KnownReply.HashOf(reply, wire);
                if (hash != last)
                {
                    last = hash;
                    isHeld = true;
                    yield return reply;
                }
                else if (isHeld)
                {
                    await Task.Delay(BetweenRepeats, _link.Time, cancellationToken).ConfigureAwait(false);
                }

                isHeld = true;
                continue;
            }

            var isUnchanged = isHeld && outcome is AskOutcome<TReply>.TimedOut;
            isHeld = false;
            if (!isUnchanged)
            {
                await WaitAsync(actor.Path, ++failures, outcome, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task WaitAsync<TReply>(ActorPath actor, int failures, AskOutcome<TReply> outcome, CancellationToken cancellationToken)
    {
        if (_link.IsEnded)
        {
            throw new ObjectDisposedException(_link.Options.Name, $"The node has stopped, so it no longer follows '{actor}'.");
        }

        if (failures == NodeWork.FailuresToReport)
        {
            _link.Failures.Tell(actor, new MessageStuckException($"'{actor}' is followed, but did not answer {failures} times in a row, the last time with {outcome}. It is still asked."));
        }

        var delay = _link.Options.FirstRetryDelay * Math.Pow(2, Math.Min(failures, 10) - 1);
        await Task.Delay(delay < LongestDelay ? delay : LongestDelay, _link.Time, cancellationToken).ConfigureAwait(false);
    }
}

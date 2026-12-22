namespace Meadowlark.Foundation.Actors;

/// <summary>The address of an actor that lives on another node.</summary>
internal sealed class RemoteActorRef<TMessage> : IActorRef<TMessage>
{
    private readonly ActorKind<TMessage> _kind;
    private readonly string _key;
    private readonly string _owner;
    private readonly NodeLink _link;
    private readonly NodeReplies _replies;

    public RemoteActorRef(ActorKind<TMessage> kind, ActorPath path, string owner, NodeLink link, NodeReplies replies)
    {
        _kind = kind;
        _key = path.Name;
        _owner = owner;
        _link = link;
        _replies = replies;
        Path = path;
    }

    public ActorPath Path { get; }

    private TimeSpan ReplyTimeout => _link.Options.ReplyTimeout;

    public TellOutcome Tell(TMessage message)
    {
        _link.Send(_owner, Frame(message, new Sending(WireConfirm.None, TimeSpan.Zero, null)));
        return TellOutcomes.Accepted;
    }

    public async ValueTask<TellOutcome> TellAsync(TMessage message, CancellationToken cancellationToken)
    {
        var frame = Frame(message, new Sending(WireConfirm.Taken, ReplyTimeout, null));
        while (true)
        {
            // The owner answers within the wait it was given, full mailbox or not, so twice that means it is gone.
            using var limit = new CancellationTokenSource(ReplyTimeout * 2, _link.Time);
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
            byte[]? answer;
            try
            {
                answer = await _link.RequestAsync(_owner, frame, wait.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (limit.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                answer = null;
            }

            var told = answer is null ? new TellOutcome.Unreachable(_owner) : Told(answer);
            if (told is not TellOutcome.MailboxFull)
            {
                return told;
            }
        }
    }

    public async ValueTask<DeliveryOutcome> DeliverAsync(
        TMessage message, TimeSpan? timeout, CommandId? command, CancellationToken cancellationToken)
    {
        var limit = timeout ?? ReplyTimeout;
        using var deadline = new CancellationTokenSource(limit, _link.Time);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        try
        {
            var frame = Frame(message, new Sending(WireConfirm.Handled, limit, command));
            var answer = await _link.RequestAsync(_owner, frame, wait.Token).ConfigureAwait(false);
            if (answer is null)
            {
                return new DeliveryOutcome.NotAccepted(new TellOutcome.Unreachable(_owner));
            }

            return WireFrame.ReadAnswer(answer).Answer switch
            {
                WireAnswer.Handled => new DeliveryOutcome.Handled(),
                WireAnswer.Failed => new DeliveryOutcome.Failed(),
                WireAnswer.TimedOut => new DeliveryOutcome.TimedOut(),
                _ => new DeliveryOutcome.NotAccepted(Told(answer)),
            };
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return new DeliveryOutcome.TimedOut();
        }
    }

    public ValueTask<AskOutcome<TReply>> Ask<TReply>(
        Func<IReplyTo<TReply>, TMessage> request, TimeSpan? timeout, CancellationToken cancellationToken) =>
        AskExchange.RunAsync(this, request, timeout ?? ReplyTimeout, _link.Time, cancellationToken);

    private static TellOutcome Told(byte[] bytes)
    {
        var (answer, reason) = WireFrame.ReadAnswer(bytes);
        return answer switch
        {
            WireAnswer.Accepted => TellOutcomes.Accepted,
            WireAnswer.MailboxFull => TellOutcomes.MailboxFull,
            WireAnswer.Stopped => TellOutcomes.Stopped,
            WireAnswer.Refused => new TellOutcome.Refused(reason),
            _ => throw new InvalidOperationException($"Expected whether the message was accepted, but the answer was {answer}."),
        };
    }

    private byte[] Frame(TMessage message, Sending sending) => WireFrame.Write(json =>
    {
        json.WriteString(WireFrame.Kind, _kind.Name);
        json.WriteString(WireFrame.Key, _key);
        json.WriteString(WireFrame.Confirm, sending.Confirm.ToString());
        json.WriteNumber(WireFrame.Wait, (long)sending.Wait.TotalMilliseconds);
        if (sending.Command is { } command)
        {
            json.WriteString(WireFrame.Source, command.Source);
            json.WriteNumber(WireFrame.Number, command.Number);
        }

        new WireWriter(json, _replies).Field(WireFrame.Message, message, _kind.Wire);
    });
}

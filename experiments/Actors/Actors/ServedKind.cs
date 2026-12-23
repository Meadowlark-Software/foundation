using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>A kind this node serves: its actors by key, each started by the first message to it.</summary>
internal sealed class ServedKind<TMessage> : IServedKind
{
    private readonly ActorKind<TMessage> _kind;
    private readonly Func<string, IActorRole<TMessage>> _factory;
    private readonly SpawnOptions _options;
    private readonly ActorRuntime _runtime;
    private readonly ActorChildren _actors;

    public ServedKind(ActorKind<TMessage> kind, Func<string, IActorRole<TMessage>> factory, SpawnOptions options, ActorRuntime runtime)
    {
        _kind = kind;
        _factory = factory;
        _options = options;
        _runtime = runtime;
        _actors = new ActorChildren(ActorPath.TopLevel(kind.Name), runtime);
    }

    public ActorKind<TMessage> Kind => _kind;

    public TimeProvider Time => _runtime.Time;

    public TimeSpan ReplyTimeout => _options.ReplyTimeout;

    /// <summary>Gets what follows its actors. Not null, as only a node serves a kind.</summary>
    public NodeFollows Follows => _runtime.Node!.Follows;

    public MailboxActorCell<TMessage>? Find(string key)
    {
        try
        {
            return _actors.FindOrSpawn(key, () => _factory(key), _options, _kind);
        }
        catch (Exception error)
        {
            // Its factory's, or what it lacks. A sender on another node learns of it, if it waits for an answer at all.
            _runtime.Failures.Tell(ActorPath.TopLevel(_kind.Name).Child(key), error);
            throw;
        }
    }

    public void Start(string key) => Find(key);

    public void StartMarked(string key) => Find(key)?.Post(new Envelope<TMessage>.FoundMarked());

    public void ReadAgain(string key) => Find(key)?.Post(new Envelope<TMessage>.SavedElsewhere());

    public Task<bool> ForgetSentAsync(string key, CommandId command, SentAnswer answer) =>
        PostAsync(key, done => new Envelope<TMessage>.SentHandled(command, answer, done) { Trace = answer.Trace });

    public Task<bool> RemindAsync(string key, Reminder reminder) =>
        PostAsync(key, done => new Envelope<TMessage>.ReminderDue(reminder.Command, done) { Trace = reminder.Trace });

    public Task<bool> SettleSetAsideAsync(string key, CommandId command, bool isRetry) =>
        PostAsync(key, done => new Envelope<TMessage>.SetAsideSettled(command, isRetry, done));

    public void FinishCommand(string key, CommandId command, TimeSpan wait) => Find(key)?.Post(new Envelope<TMessage>.CommandFinished(command, wait));

    public KeyedActorRef<TMessage> Get(string key) => new(this, key, ActorPath.TopLevel(_kind.Name).Child(key));

    public IReadOnlyList<(ActorPath Actor, Task Stopped)> StopMoved(Func<ActorPath, bool> isHere) => _actors.StopWhere(actor => !isHere(actor));

    // What an actor throws as it stops is reported as any failure is, and must not keep the node from stopping.
    public async Task StopAsync() => await _actors.StopAllAsync(close: true).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

    public async ValueTask<byte[]> ReceiveAsync(string key, JsonElement message, Sending sending, NodeReplies replies)
    {
        if (sending is { RepliesTo: { } request, Command: { } command })
        {
            var reply = System.Text.Encoding.UTF8.GetBytes(message.GetRawText());
            var isHandled = await PostAsync(key, done => new Envelope<TMessage>.LateReply(Request: request, Reply: reply, Command: command, Done: done)).ConfigureAwait(false);
            return WireFrame.WriteAnswer(isHandled ? WireAnswer.Handled : WireAnswer.Failed);
        }

        if (sending is { Event: { } given, Command: { } number })
        {
            var delivery = new Delivery(number) { Event = given, Wait = sending.Wait };
            return Answer(await Get(key).DeliverAsync(default, sending.Wait, delivery, CancellationToken.None).ConfigureAwait(false), delivery);
        }

        // Until the message is in the mailbox nothing here awaits, unless the mailbox is full, so messages keep their order.
        return _kind.Decode(message) switch
        {
            DecodeOutcome<TMessage>.Malformed malformed => WireFrame.WriteAnswer(WireAnswer.Refused, malformed.Reason),
            DecodeOutcome<TMessage>.Decoded decoded => await GiveAsync(Get(key), decoded.Message, sending, replies, new Delivery(sending.Command)
            {
                SentAt = sending.SentAt,
                Wait = sending.Wait,
                Failures = sending.Failures,
                Wanted = sending.WantsReply ? _kind.Replies.Of(decoded.Message) : null,
                Json = sending.Command is null ? null : System.Text.Encoding.UTF8.GetBytes(message.GetRawText()),
            }).ConfigureAwait(false),
        };
    }

    /// <returns>What the actor says of it, or <see langword="false"/> if it stops first.</returns>
    private Task<bool> PostAsync(string key, Func<TaskCompletionSource<bool>, Envelope<TMessage>> envelope)
    {
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        return Find(key)?.Post(envelope(done)) is true ? done.Task : Task.FromResult(false);
    }

    private async ValueTask<byte[]> GiveAsync(KeyedActorRef<TMessage> actor, TMessage message, Sending sending, NodeReplies replies, Delivery delivery)
    {
        var replyTo = sending.ReplyTo is null ? null : _kind.Replies.Of(message).Import(sending.ReplyTo, replies);
        if (replyTo is not null && sending.Known is { } known)
        {
            replyTo = _kind.Replies.Of(message).Follow(replyTo, known, Time);
        }

        return sending.Confirm switch
        {
            WireConfirm.None => WireFrame.WriteAnswer(actor.Tell(message, replyTo)),
            WireConfirm.Taken => await TakeAsync(actor, message, replyTo, sending.Wait).ConfigureAwait(false),
            WireConfirm.Handled => Answer(await actor.DeliverAsync(message, sending.Wait, delivery, CancellationToken.None).ConfigureAwait(false), delivery),
            _ => throw new ArgumentOutOfRangeException(nameof(sending), sending.Confirm, "Expected None, Taken or Handled."),
        };
    }

    private static byte[] Answer(DeliveryOutcome outcome, Delivery delivery) => outcome switch
    {
        DeliveryOutcome.Handled => WireFrame.WriteHandled(new SentAnswer(delivery.Reply, delivery.IsReplyKept)),
        DeliveryOutcome.Failed => WireFrame.WriteAnswer(WireAnswer.Failed),
        DeliveryOutcome.TimedOut => WireFrame.WriteAnswer(WireAnswer.TimedOut),
        DeliveryOutcome.NotAccepted refused => WireFrame.WriteAnswer(refused.Reason),
    };

    private async ValueTask<byte[]> TakeAsync(KeyedActorRef<TMessage> actor, TMessage message, object? replyTo, TimeSpan wait)
    {
        using var deadline = new CancellationTokenSource(wait, Time);
        try
        {
            return WireFrame.WriteAnswer(await actor.TellAsync(message, replyTo, deadline.Token).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            return WireFrame.WriteAnswer(WireAnswer.MailboxFull);
        }
    }
}

using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>A kind this node serves: its actors by key, each started by the first message to it.</summary>
internal sealed class ServedKind<TMessage> : IServedKind
{
    private readonly ActorKind<TMessage> _kind;
    private readonly Func<string, IActor<TMessage>> _factory;
    private readonly SpawnOptions _options;
    private readonly ActorRuntime _runtime;
    private readonly ActorChildren _actors;

    public ServedKind(ActorKind<TMessage> kind, Func<string, IActor<TMessage>> factory, SpawnOptions options, ActorRuntime runtime)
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

    public MailboxActorCell<TMessage>? Find(string key) => _actors.FindOrSpawn(key, () => _factory(key), _options, _kind);

    public void Start(string key) => Find(key);

    public Task<bool> ForgetSentAsync(string key, CommandId command, byte[]? reply)
    {
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        return Find(key)?.Post(new Envelope<TMessage>.SentHandled(command, reply, done)) is true ? done.Task : Task.FromResult(false);
    }

    public void FinishCommand(string key, CommandId command) => Find(key)?.Post(new Envelope<TMessage>.CommandFinished(command));

    public KeyedActorRef<TMessage> Get(string key) => new(this, key, ActorPath.TopLevel(_kind.Name).Child(key));

    public Task StopAsync() => _actors.StopAllAsync(close: true);

    public async ValueTask<byte[]> ReceiveAsync(string key, JsonElement message, Sending sending, NodeReplies replies)
    {
        // Until the message is in the mailbox nothing here awaits, unless the mailbox is full, so messages keep their order.
        return _kind.Decode(message) switch
        {
            DecodeOutcome<TMessage>.Malformed malformed => WireFrame.WriteAnswer(WireAnswer.Refused, malformed.Reason),
            DecodeOutcome<TMessage>.Decoded decoded => await GiveAsync(Get(key), decoded.Message, sending, replies, new Delivery(sending.Command)
            {
                Failures = sending.Failures,
                Wanted = sending.WantsReply ? _kind.Replies.Of(decoded.Message) : null,
                Json = sending.Command is null ? null : System.Text.Encoding.UTF8.GetBytes(message.GetRawText()),
            }).ConfigureAwait(false),
        };
    }

    private async ValueTask<byte[]> GiveAsync(KeyedActorRef<TMessage> actor, TMessage message, Sending sending, NodeReplies replies, Delivery delivery)
    {
        var replyTo = sending.ReplyTo is null ? null : _kind.Replies.Of(message).Import(sending.ReplyTo, replies);
        return sending.Confirm switch
        {
            WireConfirm.None => WireFrame.WriteAnswer(actor.Tell(message, replyTo)),
            WireConfirm.Taken => await TakeAsync(actor, message, replyTo, sending.Wait).ConfigureAwait(false),
            WireConfirm.Handled => await actor.DeliverAsync(message, sending.Wait, delivery, CancellationToken.None).ConfigureAwait(false) switch
            {
                DeliveryOutcome.Handled => WireFrame.WriteHandled(delivery.Reply),
                DeliveryOutcome.Failed => WireFrame.WriteAnswer(WireAnswer.Failed),
                DeliveryOutcome.TimedOut => WireFrame.WriteAnswer(WireAnswer.TimedOut),
                DeliveryOutcome.NotAccepted refused => WireFrame.WriteAnswer(refused.Reason),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(sending), sending.Confirm, "Expected None, Taken or Handled."),
        };
    }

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

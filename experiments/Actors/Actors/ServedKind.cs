using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>A kind this node serves: its actors by key, each started by the first message to it.</summary>
internal sealed class ServedKind<TMessage> : IServedKind
{
    private readonly ActorKind<TMessage> _kind;
    private readonly Func<string, IActor<TMessage>> _factory;
    private readonly SpawnOptions _options;
    private readonly TimeProvider _time;
    private readonly ActorChildren _actors;

    public ServedKind(ActorKind<TMessage> kind, Func<string, IActor<TMessage>> factory, SpawnOptions options, TimeProvider time)
    {
        _kind = kind;
        _factory = factory;
        _options = options;
        _time = time;
        _actors = new ActorChildren(ActorPath.TopLevel(kind.Name), time);
    }

    public TimeProvider Time => _time;

    public TimeSpan ReplyTimeout => _options.ReplyTimeout;

    public IActorRef<TMessage>? Find(string key) => _actors.FindOrSpawn(key, () => _factory(key), _options);

    public Task StopAsync() => _actors.StopAllAsync(close: true);

    public async ValueTask<byte[]> ReceiveAsync(string key, JsonElement message, WireConfirm confirm, TimeSpan wait, IReplyDirectory replies)
    {
        // Until the message is in the mailbox nothing here awaits, unless the mailbox is full, so messages keep their order.
        return _kind.Decode(message, replies) switch
        {
            DecodeOutcome<TMessage>.Malformed malformed => WireFrame.WriteAnswer(WireAnswer.Refused, malformed.Reason),
            DecodeOutcome<TMessage>.Decoded decoded => Find(key) is { } actor
                ? await GiveAsync(actor, decoded.Message, confirm, wait).ConfigureAwait(false)
                : WireFrame.WriteAnswer(WireAnswer.Stopped),
        };
    }

    private async ValueTask<byte[]> GiveAsync(IActorRef<TMessage> actor, TMessage message, WireConfirm confirm, TimeSpan wait) =>
        confirm switch
        {
            WireConfirm.None => WireFrame.WriteAnswer(actor.Tell(message)),
            WireConfirm.Taken => await TakeAsync(actor, message, wait).ConfigureAwait(false),
            WireConfirm.Handled => await actor.DeliverAsync(message, wait, CancellationToken.None).ConfigureAwait(false) switch
            {
                DeliveryOutcome.Handled => WireFrame.WriteAnswer(WireAnswer.Handled),
                DeliveryOutcome.Failed => WireFrame.WriteAnswer(WireAnswer.Failed),
                DeliveryOutcome.TimedOut => WireFrame.WriteAnswer(WireAnswer.TimedOut),
                DeliveryOutcome.NotAccepted refused => WireFrame.WriteAnswer(refused.Reason),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(confirm), confirm, "Expected None, Taken or Handled."),
        };

    private async ValueTask<byte[]> TakeAsync(IActorRef<TMessage> actor, TMessage message, TimeSpan wait)
    {
        using var deadline = new CancellationTokenSource(wait, _time);
        try
        {
            return WireFrame.WriteAnswer(await actor.TellAsync(message, deadline.Token).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            return WireFrame.WriteAnswer(WireAnswer.MailboxFull);
        }
    }
}

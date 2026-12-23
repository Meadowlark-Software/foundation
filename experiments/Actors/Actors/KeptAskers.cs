using System.Globalization;

namespace Meadowlark.Foundation.Actors;

/// <summary>Turns the reply channels one actor is given into what its state can hold, and replies to those.</summary>
internal sealed class KeptAskers<TMessage>
{
    // An address is empty when nobody waits, ask/node/id for an ask, or sent/number/source for a request that was sent.
    private const string Ask = "ask/";
    private const string Sent = "sent/";

    private readonly ActorPath _actor;
    private readonly ActorKind<TMessage>? _kind;
    private readonly ActorRuntime _runtime;
    private readonly SavedState _state;

    // Who asked for what is being handled, and the channel to them, which needs no save to reply.
    private (string Address, object ReplyTo)? _now;

    public KeptAskers(ActorPath actor, ActorKind<TMessage>? kind, ActorRuntime runtime, SavedState state)
    {
        _actor = actor;
        _kind = kind;
        _runtime = runtime;
        _state = state;
    }

    /// <summary>Notes that another message is handled next.</summary>
    public void Begin() => _now = null;

    public Asker<TReply> Keep<TReply>(IReplyTo<TReply> replyTo)
    {
        _state.CheckCanSend();
        switch (replyTo)
        {
            case NoAsker<TReply>:
                return new Asker<TReply>(string.Empty);
            case SavedReplyTo<TReply> saved:
                var command = saved.Keep();
                return Owe(string.Create(CultureInfo.InvariantCulture, $"{Sent}{command.Number}/{command.Source}"), replyTo);
            case ReplyChannel<TReply> when _runtime.Node?.Replies.Export(replyTo, WireOf<TReply>()) is { } address:
                return Owe(Ask + address, replyTo);
            default:
                throw new ArgumentException($"Expected the reply channel a handler was given, but was given a {replyTo.GetType()}.", nameof(replyTo));
        }
    }

    /// <summary>Replies at once to who asked for what is being handled. To another, sends the reply as <c>Send</c> does a message: it is saved first, and then given until it is taken.</summary>
    public void Reply<TReply>(Asker<TReply> asker, TReply reply)
    {
        _state.CheckCanSend();
        _state.Owed.Settle(asker.Address);
        if (asker.Address.Length == 0)
        {
            return;
        }

        if (_now is { ReplyTo: IReplyTo<TReply> channel } now && now.Address == asker.Address)
        {
            channel.Reply(reply);
            return;
        }

        var wire = WireOf<TReply>();
        var json = WireFrame.WriteValue(json => wire.Write(new WireWriter(json), reply));
        if (asker.Address.StartsWith(Ask, StringComparison.Ordinal))
        {
            Send(new UnsentMessage(Number: 0, Kind: UnsentMessage.ToAsk, Key: asker.Address[Ask.Length..], Json: json, WantsReply: false));
        }
        else if (asker.Address.StartsWith(Sent, StringComparison.Ordinal)
            && asker.Address.Split('/', 3) is [_, var number, var source]

            // A source is the path of who sends under it, and an ID.
            && source.Split('@')[0].Split('/') is ["", var kind, var key])
        {
            Send(new UnsentMessage(Number: 0, Kind: kind, Key: key, Json: json, WantsReply: false)
            {
                RepliesTo = new CommandId(source, ulong.Parse(number, CultureInfo.InvariantCulture)),
            });
        }
        else
        {
            throw new ArgumentException($"Expected an asker that a handler was given, but was given '{asker.Address}'.", nameof(asker));
        }
    }

    private void Send(UnsentMessage reply) => _state.Work.Outbox.AddReply(_actor, reply, _runtime.Time);

    private Asker<TReply> Owe<TReply>(string address, IReplyTo<TReply> replyTo)
    {
        _state.Owed.Add(address);
        _now = (address, replyTo);
        return new Asker<TReply>(address);
    }

    private IWireValue<TReply> WireOf<TReply>() => _kind?.Replies.WireOf<TReply>()
        ?? throw new InvalidOperationException($"'{_actor}' cannot reply later with a {typeof(TReply)}, as no request of its kind has one for its reply.");
}

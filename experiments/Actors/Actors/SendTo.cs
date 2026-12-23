namespace Meadowlark.Foundation.Actors;

/// <summary>Adds the messages to one actor to those that another saves and then sends.</summary>
internal sealed class SendTo<TMessage> : ISendTo<TMessage>
{
    private readonly SavedState _sender;
    private readonly ActorKind<TMessage> _kind;
    private readonly string _key;

    public SendTo(SavedState sender, ActorKind<TMessage> kind, string key)
    {
        _sender = sender;
        _kind = kind;
        _key = key;
    }

    public void Send(TMessage message) => _sender.Send((_kind, _key), message);
}

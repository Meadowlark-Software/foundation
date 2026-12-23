namespace Meadowlark.Foundation.Actors.Testing;

/// <summary>What a projection that is worked out again has besides its events: what is known of each, and nothing else.</summary>
/// <typeparam name="TMessage">The projection's protocol.</typeparam>
internal sealed class RebuildContext<TMessage> : IActorContext<TMessage>, IGivenEvent
{
    public GivenEvent? Event { get; set; }

    public IActorRef<TMessage> Self => throw Refused();

    public TimeProvider Time => throw Refused();

    public CancellationToken Stopping => throw Refused();

    public CommandId? Command => throw Refused();

    public IReplyTo<TReply> ReplyTo<TReply>(IRequest<TReply> request) => throw Refused();

    public Asker<TReply> AskerOf<TReply>(IRequest<TReply> request) => throw Refused();

    public void Reply<TReply>(Asker<TReply> asker, TReply reply) => throw Refused();

    public IActorRef<TChild> Spawn<TChild>(string name, Func<IActor<TChild>> factory, SpawnOptions? options = null) => throw Refused();

    public void Send<TOther>(IActorRef<TOther> actor, TOther message) => throw Refused();

    public void Publish<TEvent, TKey>(EventStream<TEvent, TKey> stream, TEvent published) => throw Refused();

    public void Remind(TMessage message, TimeSpan delay) => throw Refused();

    public void CancelReminder(TMessage message) => throw Refused();

    public void Watch<TOther>(IActorRef<TOther> other) => throw Refused();

    public void Unwatch<TOther>(IActorRef<TOther> other) => throw Refused();

    public ITimer Schedule(TMessage message, TimeSpan delay, TimeSpan? period = null) => throw Refused();

    public void Run<TResult>(Func<CancellationToken, Task<TResult>> work, Func<TResult, TMessage> done, Func<Exception, TMessage>? failed = null) => throw Refused();

    public void Run<TReply>(IReplyTo<TReply> replyTo, Func<CancellationToken, Task<TReply>> work) => throw Refused();

    public void Stop() => throw Refused();

    // A generated Receive uses none of them for an event, and a projection's handlers take no context, or it does not compile.
    private static InvalidOperationException Refused() => new("A projection may use only its events and its own state.");
}

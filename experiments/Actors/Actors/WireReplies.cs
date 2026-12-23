namespace Meadowlark.Foundation.Actors;

/// <summary>How the replies to a protocol's requests cross between processes. The generator makes one for each kind.</summary>
public sealed class WireReplies
{
    private readonly Dictionary<Type, IWireReply> _byRequest = [];

    /// <summary>Adds a request.</summary>
    /// <typeparam name="TRequest">The request.</typeparam>
    /// <typeparam name="TReply">Its reply.</typeparam>
    /// <param name="wire">How the reply is written.</param>
    /// <returns>These replies.</returns>
    public WireReplies With<TRequest, TReply>(IWireValue<TReply> wire)
        where TRequest : IRequest<TReply>
    {
        _byRequest.Add(typeof(TRequest), new WireReply<TReply>(wire));
        return this;
    }

    /// <returns>How a type of reply is written, or <see langword="null"/> if no request has it.</returns>
    internal IWireValue<TReply>? WireOf<TReply>() => _byRequest.Values.OfType<WireReply<TReply>>().FirstOrDefault()?.Wire;

    internal IWireReply Of<TMessage>(TMessage message) =>
        Request.CaseOf(message) is { } request && _byRequest.TryGetValue(request.GetType(), out var reply)
            ? reply
            : throw new FormatException("A reply address came with a message that has no reply.");
}

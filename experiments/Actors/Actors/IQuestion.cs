namespace Meadowlark.Foundation.Actors;

/// <summary>Marks a request that only reads, so asking it again, or failing after it is answered, does no harm.</summary>
/// <typeparam name="TReply">The reply's type.</typeparam>
/// <remarks>
/// A handler that changes its actor or tells another anything fails the build. In return, an actor that keeps its state
/// may ask it: what a plain <see cref="IRequest{TReply}"/> did to the other actor would stand if the asker then failed.
/// </remarks>
public interface IQuestion<TReply> : IRequest<TReply>;

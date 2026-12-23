namespace Meadowlark.Foundation.Actors;

/// <summary>Marks a message that has a reply, which its handler returns.</summary>
/// <typeparam name="TReply">The reply's type.</typeparam>
/// <remarks>A request holds nothing of its asker, so it can also be told or saved; its reply then goes nowhere. One that only
/// reads should be an <see cref="IQuestion{TReply}"/>.</remarks>
public interface IRequest<TReply>;

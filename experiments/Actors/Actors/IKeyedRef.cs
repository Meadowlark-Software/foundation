namespace Meadowlark.Foundation.Actors;

/// <summary>An address made of a kind and key, which can be saved and found again in any process.</summary>
internal interface IKeyedRef<TMessage>
{
    ActorKind<TMessage> Kind { get; }
}

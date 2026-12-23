namespace Meadowlark.Foundation.Actors;

/// <summary>The reply channel of one who follows an actor, whatever the reply's type.</summary>
internal interface IFollowReplyTo
{
    /// <summary>Gets when the asker stops waiting, as a timestamp of the actor's clock.</summary>
    long Until { get; }

    /// <summary>Gets or sets what is done when the reply is the one that the asker has.</summary>
    Action? Same { get; set; }

    /// <returns>A channel to the same asker, to ask the question again with.</returns>
    object Again();
}

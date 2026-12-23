namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>A <c>Handle</c> method for one case of the protocol.</summary>
/// <param name="Case">The case's fully qualified name, with <c>global::</c>.</param>
/// <param name="Extras">What it takes after the message, in order, each one of the names below.</param>
/// <param name="IsAsync">Whether it returns a <c>ValueTask</c>.</param>
/// <param name="ReturnsReply">Whether it returns the reply, in that task if it is async.</param>
internal sealed record Handler(string Case, EquatableArray<string> Extras, bool IsAsync, bool ReturnsReply)
{
    public const string Context = "IActorContext";

    /// <summary>Where the reply goes, to use before the handler is done or to pass on.</summary>
    public const string ReplyTo = "IReplyTo";

    /// <summary>What is known of the event, besides what it says.</summary>
    public const string EventInfo = "EventInfo";

    /// <summary>Who asked, to keep in the state.</summary>
    public const string Asker = "Asker";
}

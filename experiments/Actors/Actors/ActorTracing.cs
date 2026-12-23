using System.Diagnostics;

namespace Meadowlark.Foundation.Actors;

/// <summary>The spans of what actors do. A trace goes on through what a handler tells, asks and sends, even after a crash.</summary>
/// <remarks>Static: an activity source is meant to be shared, and holds nothing but its listeners.</remarks>
internal static class ActorTracing
{
    private static readonly ActivitySource Source = new("Meadowlark.Foundation.Actors");

    /// <summary>Starts the span of an actor handling an envelope, unless that is only the runtime's own.</summary>
    public static Activity? Handle<TMessage>(ActorPath actor, Envelope<TMessage> envelope) => envelope switch
    {
        Envelope<TMessage>.Message told => Start(ActivityKind.Consumer, actor, told.Delivery?.Event is null ? Request.CaseOf(told.Value)?.GetType().Name ?? "nothing" : "event", envelope.Trace),
        Envelope<TMessage>.ReminderDue => Start(ActivityKind.Consumer, actor, "reminder", envelope.Trace),
        Envelope<TMessage>.LateReply or Envelope<TMessage>.SentHandled { Answer.Reply: not null } => Start(ActivityKind.Consumer, actor, "reply", envelope.Trace),
        _ => null,
    };

    /// <summary>Starts the span of a node taking a message from another, which ends when it has answered.</summary>
    public static Activity? Receive(ActorPath actor, string? trace) => trace is null ? null : Start(ActivityKind.Server, actor, "receive", trace);

    private static Activity? Start(ActivityKind kind, ActorPath actor, string what, string? trace)
    {
        // A child of a child actor is told apart by its tag, as a span's name should be one of few.
        var name = $"{actor.Parent?.Name ?? actor.Name} {what}";
        _ = ActivityContext.TryParse(trace, null, isRemote: kind == ActivityKind.Server, out var parent);
        return Source.StartActivity(name, kind, parent)?.SetTag("actor.path", actor.ToString());
    }
}

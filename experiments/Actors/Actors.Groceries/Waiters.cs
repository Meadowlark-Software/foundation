namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Keeps those who wait for an actor to change.</summary>
/// <remarks>Static: it holds nothing itself.</remarks>
internal static class Waiters
{
    // One whose ask has timed out cannot be told apart, so the oldest are told, and ask again if they are still there.
    private const int Most = 20;

    public static IReadOnlyList<Asker<TView>> With<TView, TMessage>(IReadOnlyList<Asker<TView>> waiting, Asker<TView> asker, TView view, IActorContext<TMessage> context)
    {
        var tooMany = Math.Max(0, waiting.Count + 1 - Most);
        Tell([.. waiting.Take(tooMany)], view, context);
        return [.. waiting.Skip(tooMany), asker];
    }

    public static void Tell<TView, TMessage>(IReadOnlyList<Asker<TView>> waiting, TView view, IActorContext<TMessage> context)
    {
        foreach (var asker in waiting)
        {
            context.Reply(asker, view);
        }
    }
}

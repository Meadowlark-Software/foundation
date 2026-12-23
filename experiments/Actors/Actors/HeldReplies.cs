namespace Meadowlark.Foundation.Actors;

/// <summary>The replies made while an actor handles one message, held until its state is saved.</summary>
internal sealed class HeldReplies
{
    // Follows the handler through its awaits, so a reply channel needs no reference to the actor using it.
    private static readonly AsyncLocal<HeldReplies?> Handling = new();

    private readonly Lock _gate = new();
    private readonly List<(Action Reply, Action? Dropped)> _held = [];
    private bool? _released;

    /// <summary>Holds the replies of what the calling method runs next, or with <see langword="null"/> holds none.</summary>
    public static void Hold(HeldReplies? replies) => Handling.Value = replies;

    /// <summary>Sends a reply now, or once the message being handled is saved.</summary>
    /// <param name="reply">Sends it.</param>
    /// <param name="dropped">Runs instead if the message fails.</param>
    public static void Send(Action reply, Action? dropped = null)
    {
        if (Handling.Value is null)
        {
            reply();
        }
        else
        {
            Handling.Value.Add(reply, dropped);
        }
    }

    public void Release()
    {
        foreach (var (reply, _) in End(released: true))
        {
            reply();
        }
    }

    public void Drop()
    {
        foreach (var (_, dropped) in End(released: false))
        {
            dropped?.Invoke();
        }
    }

    /// <summary>As <see cref="Send"/>, whoever calls it.</summary>
    public void Add(Action reply, Action? dropped)
    {
        lock (_gate)
        {
            if (_released is null)
            {
                _held.Add((reply, dropped));
                return;
            }
        }

        // Work a handler left running replies after the message was saved, or failed.
        (_released is true ? reply : dropped)?.Invoke();
    }

    private (Action Reply, Action? Dropped)[] End(bool released)
    {
        lock (_gate)
        {
            _released = released;
            (Action Reply, Action? Dropped)[] held = [.. _held];
            _held.Clear();
            return held;
        }
    }
}

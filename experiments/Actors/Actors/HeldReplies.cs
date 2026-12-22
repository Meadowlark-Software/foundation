namespace Meadowlark.Foundation.Actors;

/// <summary>The replies made while an actor handles one message, held until its state is saved.</summary>
internal sealed class HeldReplies
{
    // Follows the handler through its awaits, so a reply channel needs no reference to the actor using it.
    private static readonly AsyncLocal<HeldReplies?> Handling = new();

    private readonly Lock _gate = new();
    private readonly List<Action> _held = [];
    private bool? _released;

    /// <summary>Holds the replies of what the calling method runs next, or with <see langword="null"/> holds none.</summary>
    public static void Hold(HeldReplies? replies) => Handling.Value = replies;

    /// <summary>Sends a reply now, or once the message being handled is saved.</summary>
    public static void Send(Action reply)
    {
        if (Handling.Value is null || Handling.Value.TryPass(reply))
        {
            reply();
        }
    }

    public void Release()
    {
        foreach (var reply in End(released: true))
        {
            reply();
        }
    }

    public void Drop() => End(released: false);

    /// <returns>Whether to send the reply now, as work a handler left running may reply after the message is saved.</returns>
    private bool TryPass(Action reply)
    {
        lock (_gate)
        {
            if (_released is null)
            {
                _held.Add(reply);
            }

            return _released is true;
        }
    }

    private Action[] End(bool released)
    {
        lock (_gate)
        {
            _released = released;
            Action[] held = [.. _held];
            _held.Clear();
            return held;
        }
    }
}

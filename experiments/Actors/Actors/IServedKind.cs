using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>A kind this node serves, whatever its protocol.</summary>
internal interface IServedKind
{
    /// <summary>Starts an actor if it is not running.</summary>
    void Start(string key);

    /// <summary>Has an actor try a message it set aside again, or drop it.</summary>
    /// <returns>Whether it is rid of the message.</returns>
    Task<bool> SettleSetAsideAsync(string key, CommandId command, bool isRetry);

    /// <summary>Starts an actor found marked, which then finishes what it has to, and removes the mark once it stops.</summary>
    void StartMarked(string key);

    /// <summary>Has an actor read its state again, which the node that had it before may have saved since, and finish what it has to.</summary>
    void ReadAgain(string key);

    /// <summary>Has an actor forget a message it sent, now handled, and handle the reply if it wants one, and save that.</summary>
    /// <returns>Whether it did, which it does not if it stops first or cannot save.</returns>
    Task<bool> ForgetSentAsync(string key, CommandId command, SentAnswer answer);

    /// <summary>Has an actor handle a reminder that is due, unless it has or no longer wants it.</summary>
    /// <returns>Whether that is done, which it is not if the actor stops first, fails or cannot save.</returns>
    Task<bool> RemindAsync(string key, Reminder reminder);

    /// <summary>Has an actor forget, in time, a command it handled that its sender will not give again.</summary>
    void FinishCommand(string key, CommandId command, TimeSpan wait);

    /// <summary>Stops the actors that another node owns now.</summary>
    /// <returns>Those, and when each has stopped.</returns>
    IReadOnlyList<(ActorPath Actor, Task Stopped)> StopMoved(Func<ActorPath, bool> isHere);

    Task StopAsync();

    /// <returns>The answer for the sender.</returns>
    ValueTask<byte[]> ReceiveAsync(string key, JsonElement message, Sending sending, NodeReplies replies);
}

using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>A kind this node serves, whatever its protocol.</summary>
internal interface IServedKind
{
    /// <summary>Starts an actor if it is not running.</summary>
    void Start(string key);

    /// <inheritdoc cref="IActorCell.ForgetSentAsync"/>
    Task<bool> ForgetSentAsync(string key, CommandId command);

    /// <summary>Has an actor forget, in time, a command it handled that its sender will not give again.</summary>
    void FinishCommand(string key, CommandId command);

    Task StopAsync();

    /// <returns>The answer for the sender.</returns>
    ValueTask<byte[]> ReceiveAsync(string key, JsonElement message, Sending sending, NodeReplies replies);
}

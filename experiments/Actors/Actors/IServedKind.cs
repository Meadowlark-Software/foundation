using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>A kind this node serves, whatever its protocol.</summary>
internal interface IServedKind
{
    /// <summary>Starts an actor if it is not running.</summary>
    void Start(string key);

    /// <inheritdoc cref="IActorCell.ForgetSentAsync"/>
    Task<bool> ForgetSentAsync(string key, CommandId command);

    Task StopAsync();

    /// <returns>The answer for the sender.</returns>
    ValueTask<byte[]> ReceiveAsync(string key, JsonElement message, Sending sending, IReplyDirectory replies);
}

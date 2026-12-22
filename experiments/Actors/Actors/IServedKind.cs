using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>A kind this node serves, whatever its protocol.</summary>
internal interface IServedKind
{
    Task StopAsync();

    /// <returns>The answer for the sender.</returns>
    ValueTask<byte[]> ReceiveAsync(string key, JsonElement message, WireConfirm confirm, TimeSpan wait, IReplyDirectory replies);
}

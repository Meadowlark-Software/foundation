using System.Security.Cryptography;

namespace Meadowlark.Foundation.Actors;

/// <summary>A reply that one who follows an actor has, so that only another is worth telling.</summary>
/// <param name="Hash">Stands for the reply.</param>
/// <param name="Hold">How long to wait for another.</param>
internal sealed record KnownReply(string Hash, TimeSpan Hold)
{
    /// <remarks>Static: a pure function of the reply.</remarks>
    public static string HashOf<TReply>(TReply reply, IWireValue<TReply> wire) =>
        Convert.ToHexString(SHA256.HashData(WireFrame.WriteValue(json => wire.Write(new WireWriter(json), reply))));

    /// <returns>When the hold ends, as a timestamp of the clock.</returns>
    public long Until(TimeProvider time) => time.GetTimestamp() + (long)(Hold.TotalSeconds * time.TimestampFrequency);
}

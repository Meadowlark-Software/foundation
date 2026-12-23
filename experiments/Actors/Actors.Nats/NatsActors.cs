using NATS.Client.Core;
using NATS.Client.JetStream.Models;
using NATS.Client.KeyValueStore;

namespace Meadowlark.Foundation.Actors.Nats;

/// <summary>Opens all that the nodes of one application share, on one NATS server.</summary>
/// <remarks>Static: it holds nothing.</remarks>
public static class NatsActors
{
    /// <summary>Opens the way between an application's nodes, the bucket of its actors' states, and the log of its events, making what there is none of.</summary>
    /// <param name="nats">The connection, which the caller owns.</param>
    /// <param name="application">The application's name, the same for each of its nodes: letters, digits, and hyphens. Applications of other names share nothing.</param>
    /// <param name="cancellationToken">Stops the opening.</param>
    /// <param name="mostBytes">
    /// The most that the states may take, and as much again for each stream of events, or <see langword="null"/> for no limit. Some hosted
    /// servers want one. What is full refuses more, and nothing that was kept is dropped.
    /// </param>
    /// <param name="states">Changes how states are kept, such as on how many servers, or <see langword="null"/> for one copy on disk.</param>
    /// <param name="events">Changes how each stream is kept, likewise.</param>
    /// <returns>What an <see cref="ActorNode"/> is given.</returns>
    /// <exception cref="ArgumentException">The name has other characters, or none.</exception>
    public static async Task<ActorBackend> OpenAsync(
        INatsConnection nats,
        string application,
        CancellationToken cancellationToken,
        long? mostBytes = null,
        Func<NatsKVConfig, NatsKVConfig>? states = null,
        Func<StreamConfig, StreamConfig>? events = null)
    {
        if (application.Length == 0 || !application.All(each => char.IsAsciiLetterOrDigit(each) || each == '-'))
        {
            throw new ArgumentException($"An application's name must be letters, digits, and hyphens, but was '{application}'.", nameof(application));
        }

        var bucket = new NatsKVConfig(application) { MaxBytes = mostBytes ?? -1 };
        var store = await NatsActorStore.OpenAsync(nats, states?.Invoke(bucket) ?? bucket, cancellationToken).ConfigureAwait(false);
        return new ActorBackend(new NatsActorTransport(nats, $"actors.{application}"), store, new NatsEventLog(nats, application, Limit));

        StreamConfig Limit(StreamConfig stream)
        {
            stream.MaxBytes = mostBytes ?? stream.MaxBytes;
            return events?.Invoke(stream) ?? stream;
        }
    }
}

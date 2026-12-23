using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;

namespace Meadowlark.Foundation.Actors.Nats;

/// <summary>Represents an event log in JetStream: a stream for each, whose subjects end with what each event is about.</summary>
/// <remarks>
/// The stream <c>order-events</c> of the log <c>shop</c> is the JetStream stream <c>shop-order-events</c>, and an event about the
/// order <c>42</c> has the subject <c>shop.order-events.42</c>. It is made when it is first needed, and it keeps every event: one
/// that is full refuses another, rather than drop the first.
/// </remarks>
public sealed class NatsEventLog : IEventLog
{
    private const string IdHeader = "Nats-Msg-Id";
    private const string PublishedAtHeader = "Published-At";
    private const int NoMessageFound = 10037;

    private readonly ConcurrentDictionary<string, bool> _made = new(StringComparer.Ordinal);
    private readonly NatsJSContext _jetStream;
    private readonly string _name;
    private readonly Func<StreamConfig, StreamConfig> _configure;

    /// <summary>Initializes a new instance of the <see cref="NatsEventLog"/> class.</summary>
    /// <param name="nats">The connection, which the caller owns.</param>
    /// <param name="name">The log's name: letters, digits, and hyphens.</param>
    /// <param name="configure">Changes how a stream is kept, such as on how many servers, or <see langword="null"/> for one copy on disk.</param>
    public NatsEventLog(INatsConnection nats, string name, Func<StreamConfig, StreamConfig>? configure = null)
    {
        _jetStream = new NatsJSContext(nats);
        _name = name;
        _configure = configure ?? (config => config);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// JetStream itself drops a repeat for two minutes only. So the last event about the key is looked at first, and the new one is
    /// refused if another came in between.
    /// </remarks>
    public async ValueTask AppendAsync(string stream, string key, byte[] json, DateTimeOffset publishedAt, CommandId id, CancellationToken cancellationToken)
    {
        await MakeAsync(stream, cancellationToken).ConfigureAwait(false);
        var subject = $"{_name}.{stream}.{NatsNames.Escape(key)}";
        var last = await FindLastAsync(stream, subject, cancellationToken).ConfigureAwait(false);
        if (last.Id is { } added && added.Source == id.Source && added.Number >= id.Number)
        {
            return;
        }

        var answer = await _jetStream.PublishAsync(
            subject: subject,
            data: json,
            headers: new NatsHeaders { [PublishedAtHeader] = publishedAt.ToString("O", CultureInfo.InvariantCulture) },
            opts: new NatsJSPubOpts { MsgId = Write(id), ExpectedLastSubjectSequence = last.Sequence },
            cancellationToken: cancellationToken).ConfigureAwait(false);
        answer.EnsureSuccess();
    }

    /// <inheritdoc/>
    public async ValueTask<EventLogEnd> FindEndAsync(string stream, CancellationToken cancellationToken)
    {
        await MakeAsync(stream, cancellationToken).ConfigureAwait(false);
        var found = await _jetStream.GetStreamAsync(NameOf(stream), cancellationToken: cancellationToken).ConfigureAwait(false);
        return new EventLogEnd(found.Info.Created.ToString("O", CultureInfo.InvariantCulture), (ulong)found.Info.State.LastSeq);
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<LoggedEvent> ReadAsync(string stream, ulong after, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await MakeAsync(stream, cancellationToken).ConfigureAwait(false);
        var prefix = $"{_name}.{stream}.";
        var options = new NatsJSOrderedConsumerOpts { DeliverPolicy = ConsumerConfigDeliverPolicy.ByStartSequence, OptStartSeq = after + 1 };
        var consumer = await _jetStream.CreateOrderedConsumerAsync(NameOf(stream), options, cancellationToken).ConfigureAwait(false);
        await foreach (var message in consumer.ConsumeAsync<byte[]>(cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            var number = message.Metadata?.Sequence.Stream ?? throw new InvalidOperationException($"An event of '{stream}' came without its number.");
            yield return new LoggedEvent(
                Number: number,
                Key: NatsNames.Unescape(message.Subject[prefix.Length..]),
                Json: message.Data ?? [],
                PublishedAt: PublishedAtOf(message.Headers) ?? message.Metadata.Value.Timestamp);
        }
    }

    // Its source may hold any character, and a header may not.
    private static string Write(CommandId id) => $"{NatsNames.Escape(id.Source)}.{id.Number.ToString(CultureInfo.InvariantCulture)}";

    // One that another service published may not say, and is then as old as the server's copy of it.
    private static DateTimeOffset? PublishedAtOf(NatsHeaders? headers) =>
        headers is not null && headers.TryGetLastValue(PublishedAtHeader, out var written)
        && DateTimeOffset.TryParseExact(written, "O", CultureInfo.InvariantCulture, DateTimeStyles.None, out var publishedAt) ? publishedAt : null;

    private static CommandId? ReadId(string? headers)
    {
        if (headers is null)
        {
            return null;
        }

        var line = Encoding.UTF8.GetString(Convert.FromBase64String(headers)).Split("\r\n")
            .FirstOrDefault(each => each.StartsWith($"{IdHeader}:", StringComparison.OrdinalIgnoreCase));

        // One that another service published may have an ID of its own form, or none.
        return line?[(IdHeader.Length + 1)..].Trim().Split('.') is [var source, var number]
            && ulong.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            ? new CommandId(NatsNames.Unescape(source), parsed)
            : null;
    }

    private string NameOf(string stream) => $"{_name}-{stream}";

    private async Task MakeAsync(string stream, CancellationToken cancellationToken)
    {
        if (_made.ContainsKey(stream))
        {
            return;
        }

        var config = _configure(new StreamConfig(NameOf(stream), [$"{_name}.{stream}.*"]));

        // A projection worked out from what is left would be wrong with nobody knowing.
        config.Discard = StreamConfigDiscard.New;
        await _jetStream.CreateOrUpdateStreamAsync(config, cancellationToken).ConfigureAwait(false);
        _made[stream] = true;
    }

    // Asked of the server that leads the stream, as a copy could be behind.
    private async Task<(ulong Sequence, CommandId? Id)> FindLastAsync(string stream, string subject, CancellationToken cancellationToken)
    {
        try
        {
            var found = await _jetStream.GetStreamAsync(NameOf(stream), cancellationToken: cancellationToken).ConfigureAwait(false);
            var last = (await found.GetAsync(new StreamMsgGetRequest { LastBySubj = subject }, cancellationToken).ConfigureAwait(false)).Message;
            return ((ulong)last.Seq, ReadId(last.Hdrs));
        }
        catch (NatsJSApiException error) when (error.Error.ErrCode == NoMessageFound)
        {
            return (0, null);
        }
    }
}

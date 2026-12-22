using System.Globalization;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;

namespace Meadowlark.Foundation.Actors.Nats;

/// <summary>
/// Gives an actor each durable command published for it, from JetStream, and acknowledges a command only once the actor
/// has handled it, on whichever node it lives.
/// </summary>
/// <remarks>
/// A command is given at least once. An actor that keeps its state handles it once, as the two are saved together; any
/// other actor's handler must be safe to run twice. Commands are given one at a time over
/// all nodes that share the consumer, which keeps their order even when one is retried, at the cost of throughput.
/// </remarks>
public sealed class CommandInbox : IAsyncDisposable
{
    private readonly CancellationTokenSource _stopping = new();

    private CommandInbox(Func<CancellationToken, Task> run)
    {
        Completion = Task.Run(() => run(_stopping.Token));
    }

    /// <summary>Gets a task that ends when the inbox is disposed, and faults if it can no longer read commands.</summary>
    public Task Completion { get; }

    /// <summary>Starts giving a kind's commands to its actors.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys, which a command's subject ends with as <c>EncodeKey</c> writes them.</typeparam>
    /// <param name="nats">The connection, which the caller owns.</param>
    /// <param name="node">The started node that finds the actors.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="options">Where the commands are.</param>
    /// <param name="cancellationToken">Stops the start.</param>
    /// <returns>The running inbox; dispose it before the node.</returns>
    public static async Task<CommandInbox> StartAsync<TMessage, TKey>(
        INatsConnection nats, IActorNode node, ActorKind<TMessage, TKey> kind, CommandInboxOptions options, CancellationToken cancellationToken)
    {
        var jetStream = new NatsJSContext(nats);
        var stream = await jetStream.GetStreamAsync(options.Stream, cancellationToken: cancellationToken).ConfigureAwait(false);

        // A stream made again under its old name counts from 1 again, so its commands must not pass for the old ones.
        var source = $"{options.Stream}@{stream.Info.Created.ToString("O", CultureInfo.InvariantCulture)}";
        var consumer = await jetStream.CreateOrUpdateConsumerAsync(
            options.Stream,
            new ConsumerConfig(options.Consumer)
            {
                FilterSubject = $"{options.SubjectPrefix}.*",
                AckPolicy = ConsumerConfigAckPolicy.Explicit,
                AckWait = options.HandleTimeout * 2,
                MaxDeliver = options.MaxAttempts,
                MaxAckPending = 1,
            },
            cancellationToken).ConfigureAwait(false);

        return new CommandInbox(stopping => RunAsync(
            consumer, (command, token) => GiveAsync(command, node, kind, (options, source), token), stopping));
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync().ConfigureAwait(false);
        await Completion.ConfigureAwait(false);
        _stopping.Dispose();
    }

    private static async Task RunAsync(
        INatsJSConsumer consumer, Func<INatsJSMsg<byte[]>, CancellationToken, Task> give, CancellationToken stopping)
    {
        try
        {
            await foreach (var command in consumer.ConsumeAsync<byte[]>(cancellationToken: stopping).ConfigureAwait(false))
            {
                await give(command, stopping).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // Disposed; a command not yet acknowledged is sent again to the next inbox.
        }
    }

    private static async Task GiveAsync<TMessage, TKey>(
        INatsJSMsg<byte[]> command,
        IActorNode node,
        ActorKind<TMessage, TKey> kind,
        (CommandInboxOptions Options, string Source) from,
        CancellationToken stopping)
    {
        var options = from.Options;
        try
        {
            var subject = kind.DecodeKey(command.Subject[(options.SubjectPrefix.Length + 1)..]);
            switch (subject, kind.Decode(command.Data ?? []))
            {
                case (DecodeOutcome<TKey>.Decoded key, DecodeOutcome<TMessage>.Decoded message):
                    var id = command.Metadata is { } metadata ? new CommandId(from.Source, metadata.Sequence.Stream) : null;
                    var outcome = await node.Get(kind, key.Message).DeliverAsync(message.Message, options.HandleTimeout, id, stopping).ConfigureAwait(false);
                    if (outcome is DeliveryOutcome.Handled)
                    {
                        await command.AckAsync(cancellationToken: stopping).ConfigureAwait(false);
                    }
                    else
                    {
                        await command.NakAsync(new AckOpts { NakDelay = options.RetryDelay }, stopping).ConfigureAwait(false);
                    }

                    break;

                // Neither of these can ever be handled, so it is not sent again.
                case (DecodeOutcome<TKey>.Malformed malformed, _):
                    await command.AckTerminateAsync(new AckOpts { TerminateReason = malformed.Reason }, stopping).ConfigureAwait(false);
                    break;
                case (_, DecodeOutcome<TMessage>.Malformed malformed):
                    await command.AckTerminateAsync(new AckOpts { TerminateReason = malformed.Reason }, stopping).ConfigureAwait(false);
                    break;
            }
        }
        catch (NatsException)
        {
            // The connection failed on the way, so the command stays unacknowledged and JetStream sends it again.
        }
    }
}

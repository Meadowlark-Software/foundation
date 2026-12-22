using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;

namespace Meadowlark.Foundation.Actors.Nats;

/// <summary>
/// Gives an actor each durable command published for it, from JetStream, and acknowledges a command only once the actor
/// has handled it, on whichever node it lives.
/// </summary>
/// <remarks>
/// A command is given at least once, so its handler must be safe to run twice. Commands are given one at a time over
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
    /// <param name="nats">The connection, which the caller owns.</param>
    /// <param name="node">The started node that finds the actors.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="options">Where the commands are.</param>
    /// <param name="cancellationToken">Stops the start.</param>
    /// <returns>The running inbox; dispose it before the node.</returns>
    public static async Task<CommandInbox> StartAsync<TMessage>(
        INatsConnection nats, IActorNode node, ActorKind<TMessage> kind, CommandInboxOptions options, CancellationToken cancellationToken)
    {
        var consumer = await new NatsJSContext(nats).CreateOrUpdateConsumerAsync(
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

        return new CommandInbox(stopping => RunAsync(consumer, node, kind, options, stopping));
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync().ConfigureAwait(false);
        await Completion.ConfigureAwait(false);
        _stopping.Dispose();
    }

    private static async Task RunAsync<TMessage>(
        INatsJSConsumer consumer, IActorNode node, ActorKind<TMessage> kind, CommandInboxOptions options, CancellationToken stopping)
    {
        try
        {
            await foreach (var command in consumer.ConsumeAsync<byte[]>(cancellationToken: stopping).ConfigureAwait(false))
            {
                await GiveAsync(command, node, kind, options, stopping).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // Disposed; a command not yet acknowledged is sent again to the next inbox.
        }
    }

    private static async Task GiveAsync<TMessage>(
        INatsJSMsg<byte[]> command, IActorNode node, ActorKind<TMessage> kind, CommandInboxOptions options, CancellationToken stopping)
    {
        try
        {
            var key = command.Subject[(options.SubjectPrefix.Length + 1)..];
            switch (kind.Decode(command.Data ?? []))
            {
                // Neither of these can ever be handled, so it is not sent again.
                case DecodeOutcome<TMessage>.Malformed malformed:
                    await command.AckTerminateAsync(new AckOpts { TerminateReason = malformed.Reason }, stopping).ConfigureAwait(false);
                    break;
                case DecodeOutcome<TMessage>.Decoded when key.Contains('/', StringComparison.Ordinal):
                    await command.AckTerminateAsync(new AckOpts { TerminateReason = "An actor's key cannot hold '/'." }, stopping).ConfigureAwait(false);
                    break;
                case DecodeOutcome<TMessage>.Decoded decoded:
                    var outcome = await node.Get(kind, key).DeliverAsync(decoded.Message, options.HandleTimeout, stopping).ConfigureAwait(false);
                    if (outcome is DeliveryOutcome.Handled)
                    {
                        await command.AckAsync(cancellationToken: stopping).ConfigureAwait(false);
                    }
                    else
                    {
                        await command.NakAsync(new AckOpts { NakDelay = options.RetryDelay }, stopping).ConfigureAwait(false);
                    }

                    break;
            }
        }
        catch (NatsException)
        {
            // The connection failed on the way, so the command stays unacknowledged and JetStream sends it again.
        }
    }
}

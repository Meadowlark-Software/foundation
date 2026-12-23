using System.Collections.Concurrent;
using System.Text.Json;

namespace Meadowlark.Foundation.Actors.Testing;

/// <summary>
/// Carries bytes between one test's nodes, starting each at the first message to it, and has each durable message
/// arrive until it is handled, and then once more, as if the answer was lost.
/// </summary>
internal sealed class TestNetwork
{
    private readonly ConcurrentDictionary<string, Func<ReadOnlyMemory<byte>, ValueTask<byte[]>>> _listening = new(StringComparer.Ordinal);
    private readonly TestPlacement _placement;
    private readonly TestStore _store;
    private readonly TestFailures _failures;
    private readonly Func<string, Task> _start;
    private long _carried;
    private int _onTheWay;

    /// <param name="placement">Which actor each node is for.</param>
    /// <param name="store">Which saves were made to fail.</param>
    /// <param name="failures">Told of messages that are lost.</param>
    /// <param name="start">Starts a node if it is not started.</param>
    public TestNetwork(TestPlacement placement, TestStore store, TestFailures failures, Func<string, Task> start)
    {
        _placement = placement;
        _store = store;
        _failures = failures;
        _start = start;
    }

    /// <summary>Gets how many messages were ever carried.</summary>
    public long Carried => Interlocked.Read(ref _carried);

    /// <summary>Gets a value indicating whether no message is being carried now.</summary>
    public bool IsQuiet => Volatile.Read(ref _onTheWay) == 0;

    public void Listen(string node, Func<ReadOnlyMemory<byte>, ValueTask<byte[]>> receive) => _listening[node] = receive;

    public void StopListening(string node) => _listening.TryRemove(node, out _);

    /// <summary>Carries a message whose sender is not told what becomes of it.</summary>
    public async Task SendAsync(string node, byte[] message)
    {
        var answer = await CarryAsync(node, message).ConfigureAwait(false);
        if (answer is not null
            && WireFrame.ReadAnswer(answer) is { Answer: not WireAnswer.Accepted } lost
            && _placement.ActorOn(node) is { } actor)
        {
            _failures.Add(actor, new InvalidOperationException($"A message to '{actor}' was lost, as the answer was {lost.Answer}. {lost.Reason}"));
        }
    }

    /// <returns>The answer, or <see langword="null"/> once the node has stopped.</returns>
    public async Task<byte[]?> CarryAsync(string node, byte[] message)
    {
        Interlocked.Increment(ref _onTheWay);
        Interlocked.Increment(ref _carried);
        try
        {
            await _start(node).ConfigureAwait(false);
            if (!_listening.TryGetValue(node, out var receive))
            {
                return null;
            }

            return CommandIn(message) is { } command && _placement.ActorOn(node) is { } actor
                ? await RepeatAsync(receive, message, (actor, command)).ConfigureAwait(false)
                : await receive(message).ConfigureAwait(false);
        }
        finally
        {
            Interlocked.Decrement(ref _onTheWay);
        }
    }

    private async Task<byte[]> RepeatAsync(Func<ReadOnlyMemory<byte>, ValueTask<byte[]>> receive, byte[] message, (ActorPath Actor, CommandId Id) command)
    {
        // At once, where a node would wait a while. A failure that is the actor's own goes back to the sender.
        byte[] answer;
        int before;
        do
        {
            before = _store.FaultsOf(command.Actor, command.Id);
            answer = await receive(message).ConfigureAwait(false);
        }
        while (_store.FaultsOf(command.Actor, command.Id) != before);

        if (WireFrame.ReadAnswer(answer).Answer == WireAnswer.Handled)
        {
            _failures.Forgive(command.Actor, command.Id);
            await receive(message).ConfigureAwait(false);
        }
        else
        {
            // Nodes here try again at once, and one that is refused each time would keep a processor busy.
            await Task.Delay(TimeSpan.FromMilliseconds(1), TimeProvider.System).ConfigureAwait(false);
        }

        return answer;
    }

    private static CommandId? CommandIn(byte[] message)
    {
        using var document = JsonDocument.Parse(message, WireFrame.Strict);
        return document.RootElement.TryGetProperty(WireFrame.Source, out var source)
            ? new CommandId(WireValues.OfString.Read(new WireReader(source)), document.RootElement.GetProperty(WireFrame.Number).GetUInt64())
            : null;
    }
}

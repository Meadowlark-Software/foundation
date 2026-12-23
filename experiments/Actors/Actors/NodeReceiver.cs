using System.Text;
using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>Takes what a node is sent, by itself or another, and gives it to the actor it is for.</summary>
internal sealed class NodeReceiver
{
    private readonly NodeLink _link;
    private readonly NodePlacement _placement;
    private readonly NodeName _name;
    private readonly NodeKinds _kinds;
    private readonly NodeReplies _replies;

    public NodeReceiver(NodeLink link, NodePlacement placement, NodeName name, NodeKinds kinds, NodeReplies replies)
    {
        _link = link;
        _placement = placement;
        _name = name;
        _kinds = kinds;
        _replies = replies;
    }

    private string Name => _link.Options.Name;

    /// <returns>The answer for the sender.</returns>
    public async ValueTask<byte[]> ReceiveAsync(ReadOnlyMemory<byte> bytes)
    {
        try
        {
            using var document = JsonDocument.Parse(bytes, WireFrame.Strict);
            var frame = document.RootElement;
            if (frame.TryGetProperty(WireFrame.Ping, out _))
            {
                return WireFrame.WriteAnswer(WireAnswer.Accepted);
            }

            if (frame.TryGetProperty(WireFrame.NodesChanged, out _))
            {
                await _placement.RefreshAsync().ConfigureAwait(false);
                return WireFrame.WriteAnswer(WireAnswer.Accepted);
            }

            var reader = new WireReader(frame);
            if (frame.TryGetProperty(WireFrame.Reply, out _))
            {
                _replies.Complete(reader.Field(WireFrame.Reply, WireValues.OfString), reader);
                return WireFrame.WriteAnswer(WireAnswer.Accepted);
            }

            return await ReceiveMessageAsync(reader).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Whatever is wrong with another process's message is told to it, and this node runs on.
        catch (Exception error)
#pragma warning restore CA1031
        {
            _link.CountDropped("refused");
            return WireFrame.WriteAnswer(WireAnswer.Refused, error.Message);
        }
    }

    private async ValueTask<byte[]> ReceiveMessageAsync(WireReader frame)
    {
        var kind = frame.Field(WireFrame.Kind, WireValues.OfString);
        var key = frame.Field(WireFrame.Key, WireValues.OfString);
        var actor = ActorPath.TopLevel(kind).Child(key);
        if (_placement.IsMoving && !_placement.IsHere(actor))
        {
            // Its sender may have seen a node come or go first.
            await _placement.RefreshAsync().ConfigureAwait(false);
            if (!_placement.IsHere(actor))
            {
                if (frame.Json.TryGetProperty(WireFrame.Confirm, out var confirm) && confirm.ValueEquals(nameof(WireConfirm.None)))
                {
                    _link.CountDropped("moved");
                }

                return WireFrame.WriteAnswer(WireAnswer.Moved);
            }
        }

        var served = ServedHere(kind, key);
        if (!await _name.MayReceiveAsync().ConfigureAwait(false))
        {
            throw new InvalidOperationException($"This process was '{Name}', but another has taken its place.");
        }

        if (frame.Json.TryGetProperty(WireFrame.Finished, out var finished))
        {
            served.FinishCommand(key, WireFrame.ReadCommand(finished), TimeSpan.FromMilliseconds(finished.GetProperty(WireFrame.Wait).GetInt64()));
            return WireFrame.WriteAnswer(WireAnswer.Accepted);
        }

        if (frame.Json.TryGetProperty(WireFrame.ReadAgain, out _))
        {
            served.ReadAgain(key);
            return WireFrame.WriteAnswer(WireAnswer.Accepted);
        }

        if (frame.Json.TryGetProperty(WireFrame.SetAside, out var setAside))
        {
            var isRid = await served.SettleSetAsideAsync(key, WireFrame.ReadCommand(setAside), setAside.GetProperty(WireFrame.Retry).GetBoolean()).ConfigureAwait(false);
            return WireFrame.WriteAnswer(isRid ? WireAnswer.Handled : WireAnswer.Failed);
        }

        using var span = ActorTracing.Receive(actor, frame.Json.TryGetProperty(WireFrame.Trace, out var trace) ? trace.GetString() : null);
        var sending = new Sending(
            frame.Field(WireFrame.Confirm, WireValues.Enum<WireConfirm>()),
            TimeSpan.FromMilliseconds(frame.Field(WireFrame.Wait, WireValues.OfInt64)))
        {
            Command = frame.Json.TryGetProperty(WireFrame.Source, out _) ? WireFrame.ReadCommand(frame.Json) : null,
            Event = WireFrame.ReadPublishedAt(frame.Json) is { } publishedAt ? new GivenEvent(
                Encoding.UTF8.GetBytes(frame.Json.GetProperty(WireFrame.Message).GetRawText()), frame.Field(WireFrame.About, WireValues.OfString), publishedAt) : null,
            SentAt = frame.Json.TryGetProperty(WireFrame.SentAt, out var sentAt) ? DateTimeOffset.FromUnixTimeMilliseconds(sentAt.GetInt64()) : null,
            RepliesTo = frame.Json.TryGetProperty(WireFrame.RepliesTo, out var repliesTo) ? WireFrame.ReadCommand(repliesTo) : null,
            WantsReply = frame.Json.TryGetProperty(WireFrame.WantsReply, out var wants) && wants.GetBoolean(),
            Failures = frame.Json.TryGetProperty(WireFrame.Failures, out var failures) ? failures.GetInt32() : 0,
            ReplyTo = frame.Json.TryGetProperty(WireFrame.ReplyTo, out var replyTo) ? WireValues.OfString.Read(new WireReader(replyTo)) : null,
            Known = frame.Json.TryGetProperty(WireFrame.Known, out _)
                ? new KnownReply(frame.Field(WireFrame.Known, WireValues.OfString), TimeSpan.FromMilliseconds(frame.Field(WireFrame.Hold, WireValues.OfInt64)))
                : null,
        };

        var answer = await served.ReceiveAsync(key, frame.Json.GetProperty(WireFrame.Message), sending, _replies).ConfigureAwait(false);
        if (sending.Confirm == WireConfirm.None && WireFrame.ReadAnswer(answer).Answer is var outcome and not WireAnswer.Accepted)
        {
            _link.CountDropped(outcome.ToString());
        }

        return answer;
    }

    private IServedKind ServedHere(string kind, string key)
    {
        // A sender with another placement would otherwise start a second copy of an actor here.
        var owner = _placement.OwnerOf(kind, key);
        if (owner != Name)
        {
            throw new InvalidOperationException($"'{Name}' was sent a message for '{kind}/{key}', which its placement puts on '{owner}'.");
        }

        return _kinds.Find(kind) ?? throw new InvalidOperationException($"'{Name}' serves [{string.Join(", ", _kinds.Names)}], not '{kind}'.");
    }
}

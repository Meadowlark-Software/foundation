using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>
/// The last durable command an actor handled of each source, saved with its state. One is forgotten a while after its
/// sender says it will not give it again, or an actor would remember everyone that ever sent to it.
/// </summary>
internal sealed class HandledCommands
{
    public const string Commands = "commands";

    private const string Finished = "finished";
    private const string Replies = "replies";

    // Longer than a repeat already sent can still be handled, as Delivery.IsStale and NodeName see to.
    private static readonly TimeSpan Kept = TimeSpan.FromMinutes(1);

    private readonly Dictionary<string, ulong> _last = new(StringComparer.Ordinal);

    // When each source finished, in Unix milliseconds, as another process may read it.
    private readonly Dictionary<string, long> _finished = new(StringComparer.Ordinal);

    // The reply to the last command of each source that wants one, to give again if the answer was lost.
    private readonly Dictionary<string, byte[]> _replies = new(StringComparer.Ordinal);

    // Those not yet saved, which a save that fails must not lose.
    private readonly Dictionary<string, (ulong Number, long At)> _notices = new(StringComparer.Ordinal);

    // Those a save is to include, which are dropped after it. Others may come before that.
    private readonly Dictionary<string, (ulong Number, long At)> _taken = new(StringComparer.Ordinal);

    public bool Contains(CommandId command) => _last.TryGetValue(command.Source, out var last) && command.Number <= last;

    /// <returns>The reply to a command handled, if its source wants one and may still not have it.</returns>
    public byte[]? ReplyTo(CommandId command) =>
        _last.GetValueOrDefault(command.Source) == command.Number ? _replies.GetValueOrDefault(command.Source) : null;

    public void Add(CommandId command, byte[]? reply = null)
    {
        _last[command.Source] = command.Number;
        _finished.Remove(command.Source);
        _replies.Remove(command.Source);
        if (reply is not null)
        {
            _replies[command.Source] = reply;
        }
    }

    /// <summary>Notes that a source will not give a command, or any before it, again.</summary>
    /// <param name="command">The command.</param>
    /// <param name="at">When it said so, or later if a copy of the command may take longer than usual.</param>
    public void Finish(CommandId command, DateTimeOffset at)
    {
        if (Contains(command))
        {
            _notices[command.Source] = (command.Number, at.ToUnixTimeMilliseconds());
        }
    }

    /// <summary>Takes in the notices, and forgets the sources that finished long enough ago.</summary>
    public void Tidy(DateTimeOffset now)
    {
        foreach (var (source, notice) in _notices)
        {
            _taken[source] = notice;

            // One that has given another command since is not finished.
            if (_last.TryGetValue(source, out var last) && last <= notice.Number)
            {
                _finished.TryAdd(source, notice.At);
                _replies.Remove(source);
            }
        }

        var due = (now - Kept).ToUnixTimeMilliseconds();
        foreach (var (source, _) in _finished.Where(each => each.Value <= due).ToList())
        {
            _finished.Remove(source);
            _last.Remove(source);
        }
    }

    /// <summary>Drops the notices, now that what <see cref="Tidy"/> made of them is saved.</summary>
    public void DropNotices()
    {
        foreach (var taken in _taken)
        {
            ((ICollection<KeyValuePair<string, (ulong Number, long At)>>)_notices).Remove(taken);
        }

        _taken.Clear();
    }

    public void Write(Utf8JsonWriter json)
    {
        json.WriteStartObject(Commands);
        foreach (var (source, number) in _last)
        {
            json.WriteNumber(source, number);
        }

        json.WriteEndObject();
        if (_finished.Count > 0)
        {
            json.WriteStartObject(Finished);
            foreach (var (source, at) in _finished)
            {
                json.WriteNumber(source, at);
            }

            json.WriteEndObject();
        }

        if (_replies.Count > 0)
        {
            json.WriteStartObject(Replies);
            foreach (var (source, reply) in _replies)
            {
                json.WritePropertyName(source);
                json.WriteRawValue(reply);
            }

            json.WriteEndObject();
        }
    }

    public void Read(JsonElement saved)
    {
        _last.Clear();
        _finished.Clear();
        _replies.Clear();
        _taken.Clear();
        foreach (var command in saved.GetProperty(Commands).EnumerateObject())
        {
            _last[command.Name] = command.Value.GetUInt64();
        }

        if (saved.TryGetProperty(Finished, out var finished))
        {
            foreach (var source in finished.EnumerateObject())
            {
                _finished[source.Name] = source.Value.GetInt64();
            }
        }

        if (saved.TryGetProperty(Replies, out var replies))
        {
            foreach (var source in replies.EnumerateObject())
            {
                _replies[source.Name] = System.Text.Encoding.UTF8.GetBytes(source.Value.GetRawText());
            }
        }
    }
}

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

    // Longer than a repeat already sent can still be on its way. None is sent once the sender has finished.
    private static readonly TimeSpan Kept = TimeSpan.FromMinutes(1);

    private readonly Dictionary<string, ulong> _last = new(StringComparer.Ordinal);

    // When each source finished, in Unix milliseconds, as another process may read it.
    private readonly Dictionary<string, long> _finished = new(StringComparer.Ordinal);

    // Those not yet saved, which a save that fails must not lose.
    private readonly Dictionary<string, (ulong Number, long At)> _notices = new(StringComparer.Ordinal);

    public bool Contains(CommandId command) => _last.TryGetValue(command.Source, out var last) && command.Number <= last;

    public void Add(CommandId command)
    {
        _last[command.Source] = command.Number;
        _finished.Remove(command.Source);
    }

    /// <summary>Notes that a source will not give a command, or any before it, again.</summary>
    public void Finish(CommandId command, DateTimeOffset now)
    {
        if (Contains(command))
        {
            _notices[command.Source] = (command.Number, now.ToUnixTimeMilliseconds());
        }
    }

    /// <summary>Takes in the notices, and forgets the sources that finished long enough ago.</summary>
    public void Tidy(DateTimeOffset now)
    {
        foreach (var (source, notice) in _notices)
        {
            // One that has given another command since is not finished.
            if (_last.TryGetValue(source, out var last) && last <= notice.Number)
            {
                _finished.TryAdd(source, notice.At);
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
    public void DropNotices() => _notices.Clear();

    public void Write(Utf8JsonWriter json)
    {
        json.WriteStartObject(Commands);
        foreach (var (source, number) in _last)
        {
            json.WriteNumber(source, number);
        }

        json.WriteEndObject();
        if (_finished.Count == 0)
        {
            return;
        }

        json.WriteStartObject(Finished);
        foreach (var (source, at) in _finished)
        {
            json.WriteNumber(source, at);
        }

        json.WriteEndObject();
    }

    public void Read(JsonElement saved)
    {
        _last.Clear();
        _finished.Clear();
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
    }
}

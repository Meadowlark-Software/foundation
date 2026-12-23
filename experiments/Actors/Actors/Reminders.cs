using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>The messages one actor is to be given later, saved with its state.</summary>
internal sealed class Reminders
{
    private const string Saved = "reminders";
    private const string Due = "due";

    private readonly List<Reminder> _reminders = [];

    public IReadOnlyList<Reminder> All => [.. _reminders];

    public bool IsEmpty => _reminders.Count == 0;

    /// <summary>Reads those of a saved actor, without knowing its state.</summary>
    public static IReadOnlyList<Reminder> In(JsonElement saved)
    {
        var reminders = new Reminders();
        reminders.Read(saved);
        return reminders.All;
    }

    /// <summary>Adds a reminder, instead of any there is with the same message.</summary>
    public void Set(ActorPath actor, byte[] message, DateTimeOffset due)
    {
        Cancel(message);
        _reminders.Add(new Reminder(new CommandId($"{actor}@{Guid.CreateVersion7(due):N}", 1), due, message));
    }

    public void Cancel(byte[] message) => _reminders.RemoveAll(each => each.Json.AsSpan().SequenceEqual(message));

    /// <returns>The reminder, or <see langword="null"/> once it is handled, cancelled or set again.</returns>
    public Reminder? Find(CommandId command) => _reminders.Find(each => each.Command == command);

    public void Remove(Reminder reminder) => _reminders.Remove(reminder);

    public void Write(Utf8JsonWriter json)
    {
        if (IsEmpty)
        {
            return;
        }

        json.WriteStartArray(Saved);
        foreach (var each in _reminders)
        {
            json.WriteStartObject();
            json.WriteString(WireFrame.Source, each.Command.Source);
            json.WriteNumber(WireFrame.Number, each.Command.Number);
            json.WriteNumber(Due, each.Due.ToUnixTimeMilliseconds());
            json.WritePropertyName(WireFrame.Message);
            json.WriteRawValue(each.Json);
            if (each.Trace is not null)
            {
                json.WriteString(WireFrame.Trace, each.Trace);
            }

            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    public void Read(JsonElement saved)
    {
        _reminders.Clear();
        if (saved.TryGetProperty(Saved, out var all))
        {
            _reminders.AddRange(all.EnumerateArray().Select(each => new Reminder(
                WireFrame.ReadCommand(each),
                DateTimeOffset.FromUnixTimeMilliseconds(each.GetProperty(Due).GetInt64()),
                System.Text.Encoding.UTF8.GetBytes(each.GetProperty(WireFrame.Message).GetRawText()))
            {
                Trace = each.TryGetProperty(WireFrame.Trace, out var trace) ? trace.GetString() : null,
            }));
        }
    }
}

using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>The messages an actor kept failing to handle, saved with its state so that later ones could pass.</summary>
internal sealed class SetAsideMessages
{
    private const string SetAside = "setAside";

    private readonly List<SetAsideMessage> _messages = [];

    public IReadOnlyList<SetAsideMessage> All => [.. _messages];

    /// <summary>Tells whether a saved actor has any, without knowing its state.</summary>
    public static bool AreIn(JsonElement saved) => saved.TryGetProperty(SetAside, out _);

    /// <summary>Reads those of a saved actor, without knowing its state.</summary>
    public static IReadOnlyList<SetAsideMessage> In(byte[] json)
    {
        using var document = JsonDocument.Parse(json, WireFrame.Strict);
        var messages = new SetAsideMessages();
        messages.Read(document.RootElement);
        return messages.All;
    }

    public void Add(SetAsideMessage message) => _messages.Add(message);

    public void Remove(SetAsideMessage message) => _messages.RemoveAll(each => each.Command == message.Command);

    public void Write(Utf8JsonWriter json)
    {
        if (_messages.Count == 0)
        {
            return;
        }

        json.WriteStartArray(SetAside);
        foreach (var message in _messages)
        {
            json.WriteStartObject();
            json.WriteString(WireFrame.Source, message.Command.Source);
            json.WriteNumber(WireFrame.Number, message.Command.Number);
            json.WritePropertyName(WireFrame.Message);
            json.WriteRawValue(message.Json);
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    public void Read(JsonElement saved)
    {
        _messages.Clear();
        if (saved.TryGetProperty(SetAside, out var all))
        {
            _messages.AddRange(all.EnumerateArray().Select(each => new SetAsideMessage(
                WireFrame.ReadCommand(each), System.Text.Encoding.UTF8.GetBytes(each.GetProperty(WireFrame.Message).GetRawText()))));
        }
    }
}

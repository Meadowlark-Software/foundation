using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>What an actor still has to do, saved with its state, for which a node that starts must start it too.</summary>
internal sealed class SavedWork
{
    public Outbox Outbox { get; } = new();

    public SetAsideMessages SetAside { get; } = new();

    public Reminders Reminders { get; } = new();

    public bool IsAny => Outbox.HasMessages || !SetAside.IsEmpty || !Reminders.IsEmpty;

    /// <summary>Tells whether a saved actor has any, without knowing its state.</summary>
    public static bool IsIn(byte[] json)
    {
        try
        {
            using var document = JsonDocument.Parse(json, WireFrame.Strict);
            var work = new SavedWork();
            work.Read(document.RootElement);
            return work.IsAny;
        }
#pragma warning disable CA1031 // Unreadable, which starting the actor would say, so the first message to it does.
        catch (Exception)
#pragma warning restore CA1031
        {
            return false;
        }
    }

    public void Read(JsonElement saved)
    {
        Outbox.Read(saved);
        SetAside.Read(saved);
        Reminders.Read(saved);
    }
}

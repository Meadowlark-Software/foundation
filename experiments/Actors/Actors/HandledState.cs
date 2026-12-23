namespace Meadowlark.Foundation.Actors;

/// <summary>What an actor is after a message, taken as it is then, as the next may be handled while it is saved.</summary>
/// <param name="Json">All that is saved.</param>
/// <param name="Unsent">What it has to send, and what its messages are numbered under.</param>
/// <param name="Reminders">What it is to be given later.</param>
/// <param name="HasWork">Whether it must be started again when its node is.</param>
/// <param name="IsLast">Whether it then stops.</param>
internal sealed record HandledState(byte[] Json, (string? Source, IReadOnlyList<UnsentMessage> Messages) Unsent, IReadOnlyList<Reminder> Reminders, bool HasWork, bool IsLast);

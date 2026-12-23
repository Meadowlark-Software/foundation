namespace Meadowlark.Foundation.Actors;

/// <summary>A message that is confirmed once handled, as its actor's mailbox holds it.</summary>
/// <param name="Command">Which durable command it is, if one.</param>
internal sealed record Delivery(CommandId? Command)
{
    // Less than HandledCommands remembers a message for, so that no copy of one comes after that.
    private static readonly TimeSpan LongestAge = TimeSpan.FromSeconds(30);

    /// <summary>Gets what is known of the event, if it is one from a stream.</summary>
    public GivenEvent? Event { get; init; }

    /// <summary>Gets when its sender gave it, by the wall clock, or <see langword="null"/> if it may come at any time.</summary>
    public DateTimeOffset? SentAt { get; init; }

    /// <summary>Gets how long its sender waits for the answer before giving it again.</summary>
    public TimeSpan Wait { get; init; }

    /// <summary>Gets how many times the actor has failed to handle it, as far as its sender knows.</summary>
    public int Failures { get; init; }

    /// <summary>Gets the message as it came, or <see langword="null"/> if it did not cross as JSON.</summary>
    public byte[]? Json { get; init; }

    /// <summary>Gets how its reply is written, or <see langword="null"/> when its sender wants none.</summary>
    public IWireReply? Wanted { get; init; }

    /// <summary>Gets or sets the reply its sender wants, there once the message is handled, unless it is to come later.</summary>
    public byte[]? Reply { get; set; }

    /// <summary>Gets or sets a value indicating whether the actor has kept who wants the reply, to give it later.</summary>
    public bool IsReplyKept { get; set; }

    /// <summary>Gets how much longer than usual a message may take, when its sender waits long for each answer.</summary>
    public static TimeSpan Extra(TimeSpan wait) => wait * 2 > LongestAge ? (wait * 2) - LongestAge : TimeSpan.Zero;

    /// <summary>
    /// Tells whether it took so long that the actor may have forgotten that it handled it. Its sender has given up on this
    /// copy and gives another, unless it froze and was replaced meanwhile.
    /// </summary>
    public bool IsStale(DateTimeOffset now) => SentAt is { } sentAt && now - sentAt > LongestAge + Extra(Wait);
}

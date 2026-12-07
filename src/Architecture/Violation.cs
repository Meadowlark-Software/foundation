namespace Meadowlark.Foundation.Architecture;

/// <summary>One breach of a rule.</summary>
public sealed record Violation
{
    /// <summary>What breaks the rule, as named in a check's exception list: a type, project or file.</summary>
    public required string Subject { get; init; }

    /// <summary>Where it is, such as a file and line; the subject again when there is nothing more precise.</summary>
    public required string Location { get; init; }

    /// <summary>What is wrong, with the actual and expected values.</summary>
    public required string Message { get; init; }

    /// <inheritdoc/>
    public override string ToString() => $"{Location}: {Message}";

    /// <summary>Builds every violation, so each reads "location: message" with the subject named once, by the location.</summary>
    internal static Violation Of(string subject, string message, string? location = null) =>
        new() { Subject = subject, Location = location ?? subject, Message = message };
}

namespace Meadowlark.Foundation.Architecture;

/// <summary>Represents one violation of an architecture rule.</summary>
public sealed record Violation
{
    /// <summary>Gets the type, project, or file that breaks the rule, as a check's exception list names it.</summary>
    public required string Subject { get; init; }

    /// <summary>Gets the location of the violation, such as a file path, or the subject if there is nothing more precise.</summary>
    public required string Location { get; init; }

    /// <summary>Gets a description of the violation, with the actual and expected values.</summary>
    public required string Message { get; init; }

    /// <inheritdoc/>
    public override string ToString() => $"{Location}: {Message}";

    /// <summary>Creates a violation whose location defaults to its subject.</summary>
    internal static Violation Of(string subject, string message, string? location = null) =>
        new() { Subject = subject, Location = location ?? subject, Message = message };
}

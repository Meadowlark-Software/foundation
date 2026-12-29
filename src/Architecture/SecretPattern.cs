using System.Text.RegularExpressions;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Represents the shape of one kind of secret.</summary>
internal sealed record SecretPattern
{
    /// <summary>Gets the kind of secret, with its article, as a message names it.</summary>
    public required string Kind { get; init; }

    public required Regex Pattern { get; init; }
}

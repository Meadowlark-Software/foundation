using System.ComponentModel.DataAnnotations;
using System.Text;

namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Where the server is that keeps the data, and how to get in.</summary>
internal sealed record NatsSettings
{
    [Required]
    public string Url { get; init; } = "nats://localhost:4222";

    /// <summary>Gets the text of a credentials file, as a hosted server gives, or none for a server that asks for none.</summary>
    public string? Credentials { get; init; }

    /// <summary>Gets the most that the states, and each stream of events, may take on the server, which some hosted servers want to be told.</summary>
    [Range(1, long.MaxValue)]
    public long? MostBytes { get; init; }

    // Nothing that prints the settings, such as a log, is to print the credentials.
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Url = ").Append(Url);
        return true;
    }
}

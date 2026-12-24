using System.Text;
using Meadowlark.Foundation.Hosting;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.Actors.Web;

/// <summary>Where the server is that keeps the data, and how to get in.</summary>
internal sealed record NatsSettings : ICheckedSettings
{
    private const string Section = "Nats";

    public string Url { get; init; } = "nats://localhost:4222";

    /// <summary>Gets the text of a credentials file, as a hosted server gives, or none for a server that asks for none.</summary>
    public string? Credentials { get; init; }

    /// <summary>Gets the most that the states, and each stream of events, may take on the server, which some hosted servers want to be told.</summary>
    public long? MostBytes { get; init; }

    /// <exception cref="InvalidOperationException">A setting is wrong, or is not one of these.</exception>
    public static NatsSettings Read(IConfiguration configuration)
    {
        var settings = PlainSettings.Bind<NatsSettings>(configuration, Section);
        var check = new SettingsCheck(Section).RejectUnknownKeys<NatsSettings>(configuration);
        settings.Check(check);
        SettingsCheck.ThrowIfAny(check);
        return settings;
    }

    public void Check(SettingsCheck check) => check
        .Require(!string.IsNullOrWhiteSpace(Url), nameof(Url), "the address of the NATS server; it is empty")
        .Require(MostBytes is null or > 0, nameof(MostBytes), $"at least 1; it is {MostBytes}");

    // Nothing that prints the settings, such as a log, is to print the credentials.
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Url = ").Append(Url);
        return true;
    }
}

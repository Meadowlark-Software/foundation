using Meadowlark.Foundation.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>
/// Represents the settings, from the <c>Persistence:ApplicationRole</c> section, of the role the services connect as,
/// which can change rows but not tables or the server.
/// </summary>
/// <remarks>When neither the name nor the password is set, as in tests, no role is created.</remarks>
internal sealed record ApplicationRoleSettings : ICheckedSettings
{
    public const string SectionName = $"{PostgresContext.SectionName}:ApplicationRole";

    public string? Name { get; init; }

    public string? Password { get; init; }

    public void Check(SettingsCheck check) => check
        .Require(
            string.IsNullOrEmpty(Password) || !string.IsNullOrWhiteSpace(Name),
            nameof(Name),
            $"set when {SectionName}:{nameof(Password)} is; expected the role's name with its password")

        // A name alone is a password that failed to arrive, such as a missing secret: the job would skip the grants, so the
        // tables the latest migrations added would stay closed to the services.
        .Require(
            string.IsNullOrWhiteSpace(Name) || !string.IsNullOrEmpty(Password),
            nameof(Password),
            $"set when {SectionName}:{nameof(Name)} is; expected the role's password with its name, or neither")

        // Postgres and its clients prepare other characters by SASLprep before hashing, which .NET does not offer, so a
        // hash made here from them might not match the one a client makes when it signs in.
        .Require(
            Password is null || Password.All(character => character is >= ' ' and <= '~'),
            nameof(Password),
            "letters, digits, spaces and ASCII punctuation only; it has a character that is not printable ASCII");
}

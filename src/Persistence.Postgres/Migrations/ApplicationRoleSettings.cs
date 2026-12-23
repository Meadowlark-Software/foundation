using Meadowlark.Foundation.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>
/// Represents the <c>Persistence:ApplicationRole</c> section: the role the services connect as, which can change rows but
/// not tables or the server.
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
            $"set when {SectionName}:{nameof(Password)} is")

        // A name alone means the password did not arrive, such as from a missing secret. The job would skip the grants, so
        // the services could not use the tables the latest migrations added.
        .Require(
            string.IsNullOrWhiteSpace(Name) || !string.IsNullOrEmpty(Password),
            nameof(Password),
            $"set when {SectionName}:{nameof(Name)} is")

        // Postgres and its clients normalize other characters with SASLprep before hashing. .NET does not offer it, so a
        // hash computed here might not match the client's at sign-in.
        .Require(
            Password is null || Password.All(character => character is >= ' ' and <= '~'),
            nameof(Password),
            "letters, digits, spaces, and ASCII punctuation only; it has a character that is not printable ASCII");
}

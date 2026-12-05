namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>
/// The role the services connect as, which may read and change rows but not tables or the server, read from the
/// <c>Persistence:ApplicationRole</c> section. With no password set, as in tests, no role is made.
/// </summary>
internal sealed record ApplicationRoleSettings
{
    public const string SectionName = "Persistence:ApplicationRole";

    public string? Name { get; init; }

    public string? Password { get; init; }

    public void ThrowIfInvalid()
    {
        if (!string.IsNullOrEmpty(Password) && string.IsNullOrWhiteSpace(Name))
        {
            throw new InvalidOperationException(
                $"{SectionName}:{nameof(Password)} is set but {SectionName}:{nameof(Name)} is not; expected the role's name with its password.");
        }

        // Postgres and its clients prepare other characters by SASLprep before hashing, which .NET does not offer, so a
        // hash made here from them might not match the one a client makes when it signs in.
        if (Password is not null && Password.Any(character => character is < ' ' or > '~'))
        {
            throw new InvalidOperationException(
                $"{SectionName}:{nameof(Password)} has a character that is not printable ASCII; expected letters, digits, spaces and ASCII punctuation only.");
        }
    }
}

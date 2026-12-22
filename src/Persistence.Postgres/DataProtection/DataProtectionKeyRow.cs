namespace Meadowlark.Foundation.Persistence.Postgres.DataProtection;

/// <summary>Represents a row of the data protection keys table: one key or revocation, as ASP.NET's XML.</summary>
internal sealed class DataProtectionKeyRow
{
    public long Id { get; set; }

    /// <summary>Gets or sets the name ASP.NET gives the key, such as <c>key-</c> followed by its ID.</summary>
    public string? FriendlyName { get; set; }

    public required string Xml { get; set; }
}

namespace Meadowlark.Foundation.Persistence.Postgres.DataProtection;

/// <summary>A row of the data protection keys table: one key, as the XML ASP.NET writes it.</summary>
internal sealed class DataProtectionKeyRow
{
    public long Id { get; set; }

    /// <summary>The name ASP.NET gives the key, such as <c>key-</c> and its ID.</summary>
    public string? FriendlyName { get; set; }

    public required string Xml { get; set; }
}

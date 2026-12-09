namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>A table on whose rows the application role gets fewer rights than <see cref="TableRights.All"/>.</summary>
internal sealed record NarrowedTable(string Schema, string Table, TableRights Rights);

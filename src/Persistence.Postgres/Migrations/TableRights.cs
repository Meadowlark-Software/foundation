namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>What the application role may do to the rows of a table.</summary>
[Flags]
public enum TableRights
{
    /// <summary>Nothing: only the role the migrations connect as uses the table.</summary>
    None = 0,

    /// <summary>Read rows.</summary>
    Select = 1,

    /// <summary>Add rows.</summary>
    Insert = 2,

    /// <summary>Change rows.</summary>
    Update = 4,

    /// <summary>Delete rows.</summary>
    Delete = 8,

    /// <summary>Read, add, change and delete rows, as the role may by default.</summary>
    All = Select | Insert | Update | Delete,
}

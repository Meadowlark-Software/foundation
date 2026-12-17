namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>Specifies what the application role can do to the rows of a table.</summary>
[Flags]
public enum TableRights
{
    /// <summary>No rights; only the role the migrations connect as uses the table.</summary>
    None = 0,

    /// <summary>The role can read rows.</summary>
    Select = 1,

    /// <summary>The role can insert rows.</summary>
    Insert = 2,

    /// <summary>The role can update rows.</summary>
    Update = 4,

    /// <summary>The role can delete rows.</summary>
    Delete = 8,

    /// <summary>The role can read, insert, update, and delete rows. This is the default.</summary>
    All = Select | Insert | Update | Delete,
}

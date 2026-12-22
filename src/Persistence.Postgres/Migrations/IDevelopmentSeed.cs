namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>Defines one context's development data, which the migration job adds after migrating every context.</summary>
internal interface IDevelopmentSeed
{
    /// <summary>Gets the type of the context the rows go in.</summary>
    Type Context { get; }

    /// <summary>Gets the name of the development data's type, for the log.</summary>
    string Name { get; }

    /// <summary>Adds the rows.</summary>
    Task SeedAsync(CancellationToken cancellationToken);
}

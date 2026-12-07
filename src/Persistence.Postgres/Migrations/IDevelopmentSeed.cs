namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>One context's development data, which the migration job adds after migrating it.</summary>
internal interface IDevelopmentSeed
{
    /// <summary>The context the rows go in.</summary>
    Type Context { get; }

    /// <summary>The development data's type, for the log.</summary>
    string Name { get; }

    /// <summary>Adds the rows.</summary>
    Task SeedAsync(CancellationToken cancellationToken);
}

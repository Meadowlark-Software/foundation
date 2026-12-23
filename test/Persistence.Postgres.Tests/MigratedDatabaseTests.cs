using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.Persistence.Postgres.Migrations;
using Meadowlark.Foundation.Persistence.Postgres.Testing;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class MigratedDatabaseTests
{
    private const string AddItem = """INSERT INTO orders."Items" ("ItemName") VALUES ('widget')""";
    private const string DeleteItems = """DELETE FROM orders."Items" """;

    private readonly PostgresServer _server;

    public MigratedDatabaseTests(PostgresServer server)
    {
        _server = server;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheApplicationRoleMayDoWhatTheJobGrantsItAndNoMore()
    {
        var database = await MigrateAsync(await _server.CreateDatabaseAsync(Token), TableRights.Select | TableRights.Insert);

        Assert.True(await database.ApplicationRoleMayAsync(AddItem, Token));
        Assert.False(await database.ApplicationRoleMayAsync(DeleteItems, Token));
    }

    [Fact]
    public async Task WhatAStatementChangesIsNotKept()
    {
        var database = await MigrateAsync(await _server.CreateDatabaseAsync(Token), TableRights.All);

        await database.ApplicationRoleMayAsync(AddItem, Token);

        await using var connection = new NpgsqlConnection(database.ApplicationRoleConnectionString);
        await connection.OpenAsync(Token);
        await using var command = new NpgsqlCommand("""SELECT count(*) FROM orders."Items" """, connection);
        Assert.Equal(0L, await command.ExecuteScalarAsync(Token));
    }

    [Fact]
    public async Task AStatementThatFailsForAnotherReasonIsNotTakenForARefusal()
    {
        var database = await MigrateAsync(await _server.CreateDatabaseAsync(Token), TableRights.All);

        var failure = await Assert.ThrowsAsync<PostgresException>(() => database.ApplicationRoleMayAsync("DELETE FROM orders.nowhere", Token));

        Assert.Equal(PostgresErrorCodes.UndefinedTable, failure.SqlState);
    }

    [Fact]
    public async Task TheJobRunAgainKeepsTheRoleAndTakesItsNewRights()
    {
        var connectionString = await _server.CreateDatabaseAsync(Token);
        var before = await MigrateAsync(connectionString, TableRights.Select);

        var after = await MigrateAsync(connectionString, TableRights.All);

        Assert.Equal(before.ApplicationRoleConnectionString, after.ApplicationRoleConnectionString);
        Assert.True(await before.ApplicationRoleMayAsync(DeleteItems, Token));
    }

    private static Task<MigratedDatabase> MigrateAsync(string connectionString, TableRights rights) => MigratedDatabase.MigrateAsync(
        connectionString,
        TestHosts.OrdersConnection,
        builder =>
        {
            builder.AddPostgresContext<OrdersContext>(TestHosts.Orders);
            builder.AddPostgresMigration<OrdersContext>(new PostgresMigration { ApplicationRoleRights = rights });
            builder.AddPostgresMigrationJob();
        },
        Token);
}

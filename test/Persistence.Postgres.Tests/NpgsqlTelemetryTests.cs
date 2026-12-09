using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

// ServiceDefaults subscribes to the activity source and meter by this name, so a rename in Npgsql would silently take
// the database's spans and metrics off the dashboard.
public sealed class NpgsqlTelemetryTests
{
    private const string NpgsqlTelemetry = "Npgsql";

    private readonly PostgresServer _server;

    public NpgsqlTelemetryTests(PostgresServer server)
    {
        _server = server;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task NpgsqlRecordsItsCommandsAndPoolsUnderTheNameServiceDefaultsSubscribesTo()
    {
        var activities = new ConcurrentBag<string>();
        var instruments = new ConcurrentBag<string>();
        using var activityListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == NpgsqlTelemetry,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity => activities.Add(activity.DisplayName),
        };
        ActivitySource.AddActivityListener(activityListener);
        using var meterListener = new MeterListener
        {
            InstrumentPublished = (instrument, _) =>
            {
                if (instrument.Meter.Name == NpgsqlTelemetry)
                {
                    instruments.Add(instrument.Name);
                }
            },
        };
        meterListener.Start();

        await using (var connection = new NpgsqlConnection(await _server.CreateDatabaseAsync(Token)))
        {
            await connection.OpenAsync(Token);
            await using var command = new NpgsqlCommand("SELECT 1", connection);
            await command.ExecuteScalarAsync(Token);
        }

        Assert.NotEmpty(activities);
        Assert.NotEmpty(instruments);
    }
}

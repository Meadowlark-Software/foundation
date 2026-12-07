using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.ServiceDefaults.DependencyInjection;
using Meadowlark.Starling.Host.Persistence.DependencyInjection;
using Meadowlark.Starling.Notes.Persistence.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);
builder.AddServiceDefaults();
AddMigrations(builder);
builder.AddPostgresMigrationJob();
await builder.Build().RunAsync();

// Public so the architecture tests can read which contexts the job migrates without running it.
public sealed partial class Program
{
    public const string Database = "starling-db";

    // Every context the job migrates: the host's, and one call for each slice.
    public static void AddMigrations(IHostApplicationBuilder builder)
    {
        builder.AddHostMigration(Database);
        builder.AddNotesMigration(Database);
    }
}

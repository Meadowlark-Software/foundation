using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.ServiceDefaults.DependencyInjection;
using Meadowlark.Starling.Host.Persistence.DependencyInjection;
using Meadowlark.Starling.Notes.Persistence.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

const string Database = "starling-db";

var builder = Host.CreateApplicationBuilder(args);
builder.AddServiceDefaults();

builder.AddHostMigration(Database);

builder.AddNotesPersistence(Database);
builder.Services.AddNotesMigration();

builder.AddPostgresMigrationJob();
await builder.Build().RunAsync();

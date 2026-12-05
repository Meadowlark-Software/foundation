using Meadowlark.Foundation.Persistence.Postgres;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Starling.Notes.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Starling.Notes.Persistence.DependencyInjection;

// Static because extension methods must be.
public static class NotesPersistenceHostApplicationBuilderExtensions
{
    public static IHostApplicationBuilder AddNotesPersistence(this IHostApplicationBuilder builder, string connectionStringName)
    {
        builder.AddPostgresContext<NotesContext>(new PostgresContext
        {
            ConnectionStringName = connectionStringName,
            HistorySchema = NotesContext.Schema,
            SnakeCaseNames = true,
        });
        builder.Services.AddScoped<INoteRepository, EfNoteRepository>();
        return builder;
    }

    // Only the migration host calls this.
    public static IServiceCollection AddNotesMigration(this IServiceCollection services) =>
        services.AddPostgresMigration<NotesContext>();
}

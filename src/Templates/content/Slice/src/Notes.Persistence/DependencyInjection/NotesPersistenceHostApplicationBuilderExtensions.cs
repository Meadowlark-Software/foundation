using Meadowlark.Foundation.Persistence.Postgres;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Starling.Notes.Services;
using Meadowlark.Starling.Notes.Services.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Starling.Notes.Persistence.DependencyInjection;

// Static because extension methods must be.
public static class NotesPersistenceHostApplicationBuilderExtensions
{
    // The API host's one call for the slice, so adding a slice adds one line there.
    public static IHostApplicationBuilder AddNotes(this IHostApplicationBuilder builder, string connectionStringName)
    {
        builder.Services.AddNotesServices();
        return builder.AddNotesPersistence(connectionStringName);
    }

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

    // The migration host's one call for the slice.
    public static IHostApplicationBuilder AddNotesMigration(this IHostApplicationBuilder builder, string connectionStringName)
    {
        builder.AddNotesPersistence(connectionStringName);
        builder.Services.AddPostgresMigration<NotesContext>();
        return builder;
    }
}

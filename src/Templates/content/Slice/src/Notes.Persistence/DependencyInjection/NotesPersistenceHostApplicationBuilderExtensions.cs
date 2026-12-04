using Meadowlark.Foundation.Persistence.Postgres;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Starling.Notes.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Starling.Notes.Persistence.DependencyInjection;

/// <summary>Registers where the notes slice keeps its notes.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class NotesPersistenceHostApplicationBuilderExtensions
{
    /// <summary>
    /// Registers <see cref="INoteRepository"/> on Postgres, through the connection string named
    /// <paramref name="connectionStringName"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The connection string is not set.</exception>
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

    /// <summary>Has the migration job bring the notes slice's tables up to date; call it only in the migration host.</summary>
    public static IServiceCollection AddNotesMigration(this IServiceCollection services) =>
        services.AddPostgresMigration<NotesContext>();
}

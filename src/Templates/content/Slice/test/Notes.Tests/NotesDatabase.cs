using Meadowlark.Foundation.Persistence.Postgres.Testing;
using Meadowlark.Starling.Notes.Persistence;
using Meadowlark.Starling.Notes.Persistence.DependencyInjection;

namespace Meadowlark.Starling.Notes.Tests;

// A database for one test, with the tables the slice's migrations create and the services its registration adds.
internal sealed class NotesDatabase() : TestDatabase<NotesContext>((builder, database) => builder.AddNotesPersistence(database));

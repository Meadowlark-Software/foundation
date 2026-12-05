using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>Runs the grants as one server-side block in one transaction, with the name, password and schemas passed as parameters.</summary>
internal sealed class PostgresApplicationRole : IApplicationRole
{
    // The values are read from settings made with bound parameters and quoted by format, so none is pasted into SQL.
    // Granting again on every run covers the tables the latest migrations added.
    private const string Grant = """
        DO $$
        DECLARE
            role_name text := current_setting('meadowlark.role_name');
            role_password text := current_setting('meadowlark.role_password');
            schema_names text[] := string_to_array(current_setting('meadowlark.role_schemas'), ',');
            history_names text[] := string_to_array(current_setting('meadowlark.history_tables'), ',');
            schema_name text;
            history record;
        BEGIN
            IF EXISTS (SELECT FROM pg_roles WHERE rolname = role_name) THEN
                EXECUTE format('ALTER ROLE %I LOGIN PASSWORD %L', role_name, role_password);
            ELSE
                EXECUTE format('CREATE ROLE %I LOGIN PASSWORD %L', role_name, role_password);
            END IF;

            FOREACH schema_name IN ARRAY schema_names LOOP
                EXECUTE format('GRANT USAGE ON SCHEMA %I TO %I', schema_name, role_name);
                EXECUTE format('GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA %I TO %I', schema_name, role_name);
                EXECUTE format('GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA %I TO %I', schema_name, role_name);
            END LOOP;

            -- The migration history is the migration job's own: a role that could change it could make the next run skip
            -- a migration or apply one again.
            FOR history IN
                SELECT schemaname, tablename FROM pg_tables
                WHERE schemaname = ANY (schema_names) AND tablename = ANY (history_names)
            LOOP
                EXECUTE format('REVOKE INSERT, UPDATE, DELETE, TRUNCATE ON %I.%I FROM %I', history.schemaname, history.tablename, role_name);
            END LOOP;
        END
        $$;
        """;

    private readonly ApplicationRoleSettings _settings;

    public PostgresApplicationRole(ApplicationRoleSettings settings)
    {
        _settings = settings;
    }

    public async Task EnsureAsync(
        DatabaseFacade database,
        IReadOnlyCollection<string> schemas,
        IReadOnlyCollection<string> historyTables,
        CancellationToken cancellationToken)
    {
        var schemaList = string.Join(',', schemas);
        var historyList = string.Join(',', historyTables);

        await using var transaction = await database.BeginTransactionAsync(cancellationToken);
        await database.ExecuteSqlAsync($"SELECT set_config('meadowlark.role_name', {_settings.Name}, true)", cancellationToken);
        await database.ExecuteSqlAsync($"SELECT set_config('meadowlark.role_password', {_settings.Password}, true)", cancellationToken);
        await database.ExecuteSqlAsync($"SELECT set_config('meadowlark.role_schemas', {schemaList}, true)", cancellationToken);
        await database.ExecuteSqlAsync($"SELECT set_config('meadowlark.history_tables', {historyList}, true)", cancellationToken);
        await database.ExecuteSqlRawAsync(Grant, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}

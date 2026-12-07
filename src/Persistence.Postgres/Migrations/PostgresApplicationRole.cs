using System.Security.Cryptography;
using System.Text;
using Meadowlark.Foundation.Persistence.Postgres.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>
/// Runs the grants as one server-side block in one transaction, with the name, the password's SCRAM hash and the schemas
/// passed as parameters.
/// </summary>
internal sealed class PostgresApplicationRole : IApplicationRole
{
    // The values are read from settings made with bound parameters and quoted by format, so none is pasted into SQL.
    // Granting again on every run covers the tables the latest migrations added.
    private const string Grant = """
        DO $$
        DECLARE
            role_name text := current_setting('meadowlark.role_name');
            role_verifier text := current_setting('meadowlark.role_verifier');
            schema_names text[] := string_to_array(current_setting('meadowlark.role_schemas'), ',');
            history_names text[] := string_to_array(current_setting('meadowlark.history_tables'), ',');
            keys_name text := current_setting('meadowlark.keys_table');
            schema_name text;
            history record;
            keys record;
        BEGIN
            IF EXISTS (SELECT FROM pg_roles WHERE rolname = role_name) THEN
                EXECUTE format('ALTER ROLE %I LOGIN PASSWORD %L', role_name, role_verifier);
            ELSE
                EXECUTE format('CREATE ROLE %I LOGIN PASSWORD %L', role_name, role_verifier);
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

            -- The services only read the data protection keys, which this job stores. A role that could add one could add
            -- a key it knew, which ASP.NET accepts even when it encrypts its own, and so forge sessions; one that could
            -- delete them could make every cookie and protected value unreadable. The sessions table keeps every right: its
            -- store adds, renews and ends sessions, and a ticket is only read once a key unprotects it.
            FOR keys IN
                SELECT schemaname, tablename FROM pg_tables
                WHERE schemaname = ANY (schema_names) AND tablename = keys_name
            LOOP
                EXECUTE format('REVOKE INSERT, UPDATE, DELETE, TRUNCATE ON %I.%I FROM %I', keys.schemaname, keys.tablename, role_name);
            END LOOP;
        END
        $$;
        """;

    // Read before the grants, in their transaction, so a role that would keep more than the grants give is refused rather
    // than given a new password; its rights cannot be stripped safely, since it may be the administrator itself.
    private const string Excess = """
        SELECT reason AS "Value"
        FROM pg_roles AS role
        CROSS JOIN LATERAL (VALUES
            (CASE WHEN pg_has_role(role.oid, (SELECT oid FROM pg_roles WHERE rolname = current_user), 'MEMBER')
                THEN 'it is, or is a member of, ' || quote_ident(current_user) || ', the role the migrations connect as' END),
            (CASE WHEN role.rolsuper THEN 'it has SUPERUSER' END),
            (CASE WHEN role.rolcreaterole THEN 'it has CREATEROLE' END),
            (CASE WHEN role.rolcreatedb THEN 'it has CREATEDB' END),
            (CASE WHEN role.rolbypassrls THEN 'it has BYPASSRLS' END),
            (CASE WHEN role.rolreplication THEN 'it has REPLICATION' END),
            ((SELECT 'it owns, or is a member of the owner of, schema ' || string_agg(quote_ident(schema.nspname), ', ' ORDER BY schema.nspname)
                FROM pg_namespace AS schema
                WHERE schema.nspname = ANY (string_to_array(current_setting('meadowlark.role_schemas'), ','))
                    AND pg_has_role(role.oid, schema.nspowner, 'MEMBER'))),
            -- An owner may alter, drop or grant its object whatever the grants say.
            ((SELECT 'it owns, or is a member of the owner of, table, view or sequence '
                    || string_agg(quote_ident(schema.nspname) || '.' || quote_ident(relation.relname), ', ' ORDER BY schema.nspname, relation.relname)
                FROM pg_class AS relation
                JOIN pg_namespace AS schema ON schema.oid = relation.relnamespace
                WHERE schema.nspname = ANY (string_to_array(current_setting('meadowlark.role_schemas'), ','))
                    AND relation.relkind IN ('r', 'p', 'v', 'm', 'f', 'S')
                    AND pg_has_role(role.oid, relation.relowner, 'MEMBER'))),
            ((SELECT 'it owns, or is a member of the owner of, function '
                    || string_agg(quote_ident(schema.nspname) || '.' || quote_ident(function.proname), ', ' ORDER BY schema.nspname, function.proname)
                FROM pg_proc AS function
                JOIN pg_namespace AS schema ON schema.oid = function.pronamespace
                WHERE schema.nspname = ANY (string_to_array(current_setting('meadowlark.role_schemas'), ','))
                    AND pg_has_role(role.oid, function.proowner, 'MEMBER'))),
            -- Each reads or changes what the grants leave out, or acts on the server. Not every version has them all, so
            -- only those that exist are checked.
            ((SELECT 'it is a member of ' || string_agg(predefined.rolname, ', ' ORDER BY predefined.rolname)
                FROM pg_roles AS predefined
                WHERE predefined.rolname IN ('pg_read_all_data', 'pg_write_all_data', 'pg_read_server_files', 'pg_write_server_files',
                        'pg_execute_server_program', 'pg_signal_backend', 'pg_monitor', 'pg_checkpoint', 'pg_create_subscription')
                    AND pg_has_role(role.oid, predefined.oid, 'MEMBER')))
        ) AS reasons (reason)
        WHERE role.rolname = current_setting('meadowlark.role_name') AND reason IS NOT NULL
        """;

    // As Postgres makes them by default.
    private const int Iterations = 4096;
    private const int SaltLength = 16;
    private const int KeyLength = 32;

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
        // Only the hash reaches the server, so statement logging cannot write the password into its log.
        var verifier = ScramVerifier(_settings.Password!, RandomNumberGenerator.GetBytes(SaltLength));
        await database.ExecuteSqlAsync($"SELECT set_config('meadowlark.role_verifier', {verifier}, true)", cancellationToken);
        await database.ExecuteSqlAsync($"SELECT set_config('meadowlark.role_schemas', {schemaList}, true)", cancellationToken);
        await database.ExecuteSqlAsync($"SELECT set_config('meadowlark.history_tables', {historyList}, true)", cancellationToken);
        await database.ExecuteSqlAsync(
            $"SELECT set_config('meadowlark.keys_table', {DataProtectionModelBuilderExtensions.TableName}, true)",
            cancellationToken);
        var excess = await database.SqlQueryRaw<string>(Excess).ToListAsync(cancellationToken);
        if (excess.Count > 0)
        {
            throw new InvalidOperationException(
                $"{ApplicationRoleSettings.SectionName}:{nameof(ApplicationRoleSettings.Name)} names the role {_settings.Name}, but "
                + $"{string.Join("; ", excess)}; expected a role made for the application alone, which the migration job makes when it "
                + "does not exist.");
        }

        await database.ExecuteSqlRawAsync(Grant, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// The SCRAM-SHA-256 hash Postgres would store for <paramref name="password"/> with <paramref name="salt"/>, which
    /// Postgres takes as it is when given in place of a password (RFC 5802 and RFC 7677).
    /// </summary>
    internal static string ScramVerifier(string password, byte[] salt)
    {
        var salted = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, Iterations, HashAlgorithmName.SHA256, KeyLength);
        var clientKey = HMACSHA256.HashData(salted, "Client Key"u8);
        var storedKey = SHA256.HashData(clientKey);
        var serverKey = HMACSHA256.HashData(salted, "Server Key"u8);
        return $"SCRAM-SHA-256${Iterations}:{Convert.ToBase64String(salt)}${Convert.ToBase64String(storedKey)}:{Convert.ToBase64String(serverKey)}";
    }
}

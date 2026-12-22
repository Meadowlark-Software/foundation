using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Testing;

/// <summary>
/// Represents a test's own Postgres database for <typeparamref name="TContext"/>, with the tables and the services that the
/// service's own registration gives it.
/// </summary>
/// <typeparam name="TContext">The context the database is for. It must have a public constructor that takes its options.</typeparam>
/// <remarks>
/// <para>
/// Derive one sealed class for each context, such as
/// <c>internal sealed class OrdersDatabase() : TestDatabase&lt;OrdersContext&gt;((builder, database) => builder.AddOrdersPersistence(database));</c>,
/// and create it in a field initializer. xUnit creates the test class for each test, so each test gets an empty database.
/// The database needs no disposal: it is removed with the server's container.
/// </para>
/// <para>
/// The tables come from the context's migrations, or from its model if it has none. They are created once for each
/// derived class and server, and each test's database is a copy, so the registration must be the same for every
/// instance of the derived class.
/// </para>
/// <para>
/// The registration runs in an application builder whose environment is <c>Development</c> and whose only configuration
/// is the connection string. The host is not run, so no hosted service starts. Sensitive data logging is on.
/// </para>
/// </remarks>
// Abstract because the tables are kept for each derived class, so each must have one registration.
public abstract class TestDatabase<TContext>
    where TContext : DbContext
{
    private const string ConnectionName = "test";

    // Static because every test makes an instance of its own, and the tables are created once for all of them.
    private static readonly ConcurrentDictionary<(PostgresServerFixture Server, Type Database), Lazy<Task<string>>> Templates = new();

    private readonly Action<IHostApplicationBuilder, string> _register;
    private readonly PostgresServerFixture? _server;
    private Task<IServiceProvider>? _services;

    /// <summary>
    /// Initializes a new instance of the <see cref="TestDatabase{TContext}"/> class on <see cref="PostgresServerFixture.Current"/>,
    /// read when the database is first used.
    /// </summary>
    /// <param name="register">
    /// An action that calls the service's own registration of the context, with the builder and the name of the connection
    /// string to use.
    /// </param>
    protected TestDatabase(Action<IHostApplicationBuilder, string> register)
    {
        _register = register;
    }

    /// <summary>Initializes a new instance of the <see cref="TestDatabase{TContext}"/> class on <paramref name="server"/>.</summary>
    /// <param name="register">
    /// An action that calls the service's own registration of the context, with the builder and the name of the connection
    /// string to use.
    /// </param>
    /// <param name="server">The server to create the database on.</param>
    protected TestDatabase(Action<IHostApplicationBuilder, string> register, PostgresServerFixture server)
    {
        _register = register;
        _server = server;
    }

    /// <summary>Creates a context on the database, creating the database on the first call.</summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the context, which the caller disposes.</returns>
    /// <exception cref="InvalidOperationException">
    /// <para>No server was given and no <see cref="PostgresServerFixture"/> is running.</para>
    /// <para>-or-</para>
    /// <para>The registration does not register <typeparamref name="TContext"/>.</para>
    /// <para>-or-</para>
    /// <para>The assembly that holds the context's migrations could not be loaded.</para>
    /// </exception>
    public async Task<TContext> CreateContextAsync(CancellationToken cancellationToken) =>
        Activate(Options(await ServicesAsync(cancellationToken).ConfigureAwait(false)));

    /// <summary>Creates a context on the database with an interceptor, creating the database on the first call.</summary>
    /// <param name="interceptor">The interceptor to add to the context.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the context, which the caller disposes.</returns>
    /// <inheritdoc cref="CreateContextAsync(CancellationToken)" path="/exception"/>
    /// <remarks>
    /// Use it to act in the middle of the context's work, such as to commit another request's change between a read and a
    /// save.
    /// </remarks>
    public async Task<TContext> CreateContextAsync(IInterceptor interceptor, CancellationToken cancellationToken)
    {
        var options = Options(await ServicesAsync(cancellationToken).ConfigureAwait(false));
        return Activate(new DbContextOptionsBuilder<TContext>(options).AddInterceptors(interceptor).Options);
    }

    /// <summary>
    /// Creates a scope of the services the registration adds, such as a repository, creating the database on the first
    /// call.
    /// </summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the scope, which the caller disposes.</returns>
    /// <inheritdoc cref="CreateContextAsync(CancellationToken)" path="/exception"/>
    /// <remarks>Each scope has its own context, as each request to the service does.</remarks>
    public async Task<AsyncServiceScope> CreateScopeAsync(CancellationToken cancellationToken) =>
        (await ServicesAsync(cancellationToken).ConfigureAwait(false)).CreateAsyncScope();

    private static TContext Activate(DbContextOptions<TContext> options) =>
        Activator.CreateInstance(typeof(TContext), options) as TContext
        ?? throw new InvalidOperationException($"Could not create a {typeof(TContext).Name} from its options.");

    private static DbContextOptions<TContext> Options(IServiceProvider services) =>
        services.GetService<DbContextOptions<TContext>>()
        ?? throw new InvalidOperationException(
            $"The registration does not register {typeof(TContext).Name}. Call the method that calls AddPostgresContext<{typeof(TContext).Name}>.");

    // The task is stored before it is awaited, so a second call made before the first finishes waits on the same creation.
    // An attempt that fails or is canceled is cleared, so the next call tries again.
    private async Task<IServiceProvider> ServicesAsync(CancellationToken cancellationToken)
    {
        var attempt = _services ??= CreateAsync(cancellationToken);
        try
        {
            return await attempt.ConfigureAwait(false);
        }
        catch
        {
            _ = Interlocked.CompareExchange(ref _services, null, attempt);
            throw;
        }
    }

    private async Task<IServiceProvider> CreateAsync(CancellationToken cancellationToken)
    {
        var server = _server ?? PostgresServerFixture.Current;
        var key = (server, GetType());
        var template = Templates.GetOrAdd(key, _ => new Lazy<Task<string>>(() => CreateTemplateAsync(server)));
        string name;
        try
        {
            // Other tests wait for the same template, so one test's cancellation must not stop its creation.
            name = await template.Value.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch when (template.Value.IsFaulted)
        {
            _ = Templates.TryRemove(new(key, template));
            throw;
        }

        return Register(await server.CreateDatabaseAsync(name, cancellationToken).ConfigureAwait(false));
    }

    private async Task<string> CreateTemplateAsync(PostgresServerFixture server)
    {
        var connectionString = await server.CreateDatabaseAsync(CancellationToken.None).ConfigureAwait(false);
        var context = Activate(Options(Register(connectionString)));
        await using (context.ConfigureAwait(false))
        {
            if (HasMigrations(context))
            {
                await context.Database.MigrateAsync(CancellationToken.None).ConfigureAwait(false);
            }
            else
            {
                await context.Database.EnsureCreatedAsync(CancellationToken.None).ConfigureAwait(false);
            }
        }

        return new NpgsqlConnectionStringBuilder(connectionString).Database
            ?? throw new InvalidOperationException("The server's connection string names no database.");
    }

    private static bool HasMigrations(TContext context)
    {
        try
        {
            return context.Database.GetMigrations().Any();
        }
        catch (Exception exception) when (exception is FileNotFoundException or FileLoadException)
        {
            var assembly = RelationalOptionsExtension.Extract(context.GetService<IDbContextOptions>()).MigrationsAssembly;
            throw new InvalidOperationException(
                $"{typeof(TContext).Name}'s migrations are in {assembly}, which could not be loaded. Reference the project that builds {assembly} from the test project.",
                exception);
        }
    }

    // The provider is not disposed, because the contexts use it as their application service provider and outlive this
    // class's calls. EF keys its internal service providers on the options, not on this provider, so every database
    // shares one.
    private ServiceProvider Register(string connectionString)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        builder.Configuration[$"ConnectionStrings:{ConnectionName}"] = connectionString;
        _register(builder, ConnectionName);
        builder.Services.ConfigureDbContext<TContext>(options => options.EnableSensitiveDataLogging());
        return builder.Services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }
}

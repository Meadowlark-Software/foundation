using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Persistence.Postgres.Testing;

/// <summary>
/// Represents a test's own Postgres database for <typeparamref name="TContext"/>, created with its tables when the first
/// context is asked for.
/// </summary>
/// <typeparam name="TContext">The context the database is for. It needs a public constructor that takes its options.</typeparam>
/// <remarks>
/// <para>
/// Make one in a field initializer, such as <c>private readonly TestDatabase&lt;OrdersContext&gt; _database = new();</c>:
/// xUnit makes the test class for each test, so each test gets an empty database. Contexts are configured as
/// <c>AddPostgresContext</c> configures them, with sensitive data logging on. Nothing needs releasing: the database goes
/// with the server's container when the run ends.
/// </para>
/// <para>
/// The tables are created once, with <c>EnsureCreated</c>, from the model, not from migrations. Create contexts one at a
/// time, or start the first before the others.
/// </para>
/// </remarks>
public sealed class TestDatabase<TContext>
    where TContext : DbContext
{
    private readonly PostgresServerFixture? _server;
    private Task<DbContextOptions<TContext>>? _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="TestDatabase{TContext}"/> class on <see cref="PostgresServerFixture.Current"/>,
    /// read when the first context is asked for.
    /// </summary>
    public TestDatabase()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TestDatabase{TContext}"/> class on <paramref name="server"/>.</summary>
    /// <param name="server">The server to create the database on.</param>
    public TestDatabase(PostgresServerFixture server)
    {
        _server = server;
    }

    /// <summary>
    /// Gets a value indicating whether tables, columns, keys, and indexes get snake_case names, as
    /// <see cref="PostgresContext.SnakeCaseNames"/> says. The default is <see langword="true"/>.
    /// </summary>
    /// <remarks>Set it as the context's registration does, so the test's tables have the names the production tables have.</remarks>
    public bool SnakeCaseNames { get; init; } = true;

    /// <summary>Creates a context on the database, creating the database and its tables first if this is the first.</summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the context, which the caller disposes.</returns>
    /// <exception cref="InvalidOperationException">No server was given and no <see cref="PostgresServerFixture"/> is running.</exception>
    public async Task<TContext> CreateContextAsync(CancellationToken cancellationToken) =>
        Activate(await OptionsAsync(cancellationToken).ConfigureAwait(false));

    /// <summary>
    /// Creates a context on the same database whose work passes through <paramref name="interceptor"/>, for a test that
    /// acts in the middle of that work, such as another request committing between a read and a save.
    /// </summary>
    /// <param name="interceptor">The interceptor the context's work passes through.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the context, which the caller disposes.</returns>
    /// <exception cref="InvalidOperationException">No server was given and no <see cref="PostgresServerFixture"/> is running.</exception>
    public async Task<TContext> CreateContextAsync(IInterceptor interceptor, CancellationToken cancellationToken)
    {
        var options = await OptionsAsync(cancellationToken).ConfigureAwait(false);
        return Activate(new DbContextOptionsBuilder<TContext>(options).AddInterceptors(interceptor).Options);
    }

    private static TContext Activate(DbContextOptions<TContext> options) =>
        Activator.CreateInstance(typeof(TContext), options) as TContext
        ?? throw new InvalidOperationException($"Could not create a {typeof(TContext).Name} from its options.");

    // Assigned before its first await, so a second call made before the first finishes waits on the same creation. An
    // attempt that fails or is cancelled is forgotten, so the next call tries again.
    private async Task<DbContextOptions<TContext>> OptionsAsync(CancellationToken cancellationToken)
    {
        var attempt = _options ??= CreateAsync(cancellationToken);
        try
        {
            return await attempt.ConfigureAwait(false);
        }
        catch
        {
            _ = Interlocked.CompareExchange(ref _options, null, attempt);
            throw;
        }
    }

    private async Task<DbContextOptions<TContext>> CreateAsync(CancellationToken cancellationToken)
    {
        const string Name = "test";
        var server = _server ?? PostgresServerFixture.Current;
        var connectionString = await server.CreateDatabaseAsync(cancellationToken).ConfigureAwait(false);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new($"ConnectionStrings:{Name}", connectionString)])
            .Build();

        // The provider is the context's application service provider, so it is not disposed; it holds nothing to release.
        // EF keys its internal service providers on the options, not on this provider, so every database shares one.
        var services = new ServiceCollection()
            .AddPostgresContext<TContext>(
                configuration,
                new PostgresContext { ConnectionStringName = Name, SnakeCaseNames = SnakeCaseNames, ReadinessCheck = false })
            .BuildServiceProvider();
        var options = new DbContextOptionsBuilder<TContext>(services.GetRequiredService<DbContextOptions<TContext>>())
            .EnableSensitiveDataLogging()
            .Options;

        var context = Activate(options);
        await using (context.ConfigureAwait(false))
        {
            await context.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);
        }

        return options;
    }
}

using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

/// <summary>
/// Before each test, builds a host with <typeparamref name="TContext"/> on a database of its own and prepares the
/// database; after it, disposes the host.
/// </summary>
// Abstract because it only sets up the tests of a class derived from it, which adds its own registrations and data.
public abstract class ContextHostTests<TContext> : IAsyncLifetime
    where TContext : DbContext
{
    private readonly PostgresServer _server;
    private readonly PostgresContext _context;
    private IHost? _host;

    protected ContextHostTests(PostgresServer server, PostgresContext context)
    {
        _server = server;
        _context = context;
    }

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    protected IHost Host => _host ?? throw new InvalidOperationException("The host is made in InitializeAsync.");

    public async ValueTask InitializeAsync()
    {
        var builder = TestHosts.Builder(await _server.CreateDatabaseAsync(Token));
        builder.AddPostgresContext<TContext>(_context);
        Register(builder);
        _host = builder.Build();
        await InScope(async (services, token) =>
        {
            await PrepareAsync(services.GetRequiredService<TContext>(), token);
            return true;
        });
    }

    public ValueTask DisposeAsync()
    {
        _host?.Dispose();
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    /// <summary>Adds what the tests need beyond the context.</summary>
    protected virtual void Register(HostApplicationBuilder builder)
    {
    }

    /// <summary>Makes the context's tables, by its migrations unless overridden, and adds any rows every test starts with.</summary>
    protected virtual Task PrepareAsync(TContext context, CancellationToken cancellationToken) =>
        context.Database.MigrateAsync(cancellationToken);

    /// <summary>Runs <paramref name="body"/> with the services of a scope of its own.</summary>
    protected async Task<T> InScope<T>(Func<IServiceProvider, CancellationToken, Task<T>> body)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await body(scope.ServiceProvider, Token);
    }
}

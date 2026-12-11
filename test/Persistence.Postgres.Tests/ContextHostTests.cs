using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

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

    protected virtual void Register(HostApplicationBuilder builder)
    {
    }

    // Overridden to add the rows every test starts with.
    protected virtual Task PrepareAsync(TContext context, CancellationToken cancellationToken) =>
        context.Database.MigrateAsync(cancellationToken);

    protected async Task<T> InScope<T>(Func<IServiceProvider, CancellationToken, Task<T>> body)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await body(scope.ServiceProvider, Token);
    }
}

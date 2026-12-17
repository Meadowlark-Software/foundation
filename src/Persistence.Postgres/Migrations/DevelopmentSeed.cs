using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>Provides an <see cref="IDevelopmentSeed"/> that adds <typeparamref name="TData"/>'s rows to <typeparamref name="TContext"/>.</summary>
internal sealed class DevelopmentSeed<TContext, TData> : IDevelopmentSeed
    where TContext : DbContext
    where TData : IDevelopmentData<TContext>
{
    private readonly TContext _context;
    private readonly TData _data;

    public DevelopmentSeed(TContext context, TData data)
    {
        _context = context;
        _data = data;
    }

    public Type Context => typeof(TContext);

    public string Name => typeof(TData).Name;

    public Task SeedAsync(CancellationToken cancellationToken) => _data.SeedAsync(_context, cancellationToken);
}

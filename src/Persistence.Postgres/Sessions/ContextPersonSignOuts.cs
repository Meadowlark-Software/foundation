using Meadowlark.Foundation.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Persistence.Postgres.Sessions;

/// <summary>Provides an <see cref="IPersonSignOuts"/> that deletes a person's rows from <typeparamref name="TContext"/>'s sessions table.</summary>
/// <remarks>Each call uses its own scope, as <see cref="ContextTicketStore{TContext}"/> does.</remarks>
internal sealed class ContextPersonSignOuts<TContext> : IPersonSignOuts
    where TContext : DbContext
{
    private readonly IServiceScopeFactory _scopes;

    public ContextPersonSignOuts(IServiceScopeFactory scopes)
    {
        _scopes = scopes;
    }

    public async Task SignOutEverywhereAsync(string person, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(person);
        await using var scope = _scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<TContext>().Set<SessionRow>()
            .Where(session => session.Person == person)
            .ExecuteDeleteAsync(cancellationToken);
    }
}

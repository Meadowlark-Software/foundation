using System.Buffers.Text;
using System.Security.Claims;
using System.Security.Cryptography;
using Meadowlark.Foundation.Hosting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Persistence.Postgres.Sessions;

/// <summary>
/// Provides an <see cref="ITicketStore"/> that keeps sessions in <typeparamref name="TContext"/>'s sessions table, so the
/// cookie holds only a random key.
/// </summary>
/// <remarks>Each call uses its own scope, so it never saves changes the request's context is tracking.</remarks>
internal sealed class ContextTicketStore<TContext> : ITicketStore
    where TContext : DbContext
{
    /// <summary>The data protection purpose that protects the tickets.</summary>
    public const string Purpose = "Meadowlark.Foundation.Persistence.Postgres.Sessions";

    private const int KeyBytes = 32;

    private readonly IServiceScopeFactory _scopes;

    // Each ticket is protected for its own session's key, so one copied to another row cannot be read there. Otherwise,
    // someone who can write to the table could copy another person's ticket into a session of their own.
    private readonly TicketDataFormat _format;
    private readonly TimeProvider _time;

    public ContextTicketStore(IServiceScopeFactory scopes, IDataProtectionProvider protection, TimeProvider time)
    {
        _scopes = scopes;
        _format = new TicketDataFormat(protection.CreateProtector(Purpose));
        _time = time;
    }

    /// <summary>Gets the person a ticket's session belongs to, as <see cref="PersonClaims.PersonKey"/> reads it.</summary>
    internal static string? PersonOf(ClaimsPrincipal principal) => principal.PersonKey();

    public Task<string> StoreAsync(AuthenticationTicket ticket) => StoreAsync(ticket, CancellationToken.None);

    public async Task<string> StoreAsync(AuthenticationTicket ticket, CancellationToken cancellationToken)
    {
        var key = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(KeyBytes));
        await using var scope = _scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        context.Add(new SessionRow
        {
            Key = key,
            Person = PersonOf(ticket.Principal),
            Ticket = _format.Protect(ticket, key),
            ExpiresAt = ExpiryOf(ticket),
        });
        await context.SaveChangesAsync(cancellationToken);
        return key;
    }

    public Task RenewAsync(string key, AuthenticationTicket ticket) => RenewAsync(key, ticket, CancellationToken.None);

    // An update, never an insert: renewing a session that has ended must not restore it. The person is updated too, because
    // the cookie handler renews the session a request already carries when someone else signs in on it.
    public async Task RenewAsync(string key, AuthenticationTicket ticket, CancellationToken cancellationToken)
    {
        var person = PersonOf(ticket.Principal);
        var protectedTicket = _format.Protect(ticket, key);
        var expiresAt = ExpiryOf(ticket);
        await using var scope = _scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<TContext>().Set<SessionRow>()
            .Where(session => session.Key == key)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(session => session.Person, person)
                    .SetProperty(session => session.Ticket, protectedTicket)
                    .SetProperty(session => session.ExpiresAt, expiresAt),
                cancellationToken);
    }

    public Task<AuthenticationTicket?> RetrieveAsync(string key) => RetrieveAsync(key, CancellationToken.None);

    public async Task<AuthenticationTicket?> RetrieveAsync(string key, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        await using var scope = _scopes.CreateAsyncScope();
        var protectedTicket = await scope.ServiceProvider.GetRequiredService<TContext>().Set<SessionRow>()
            .AsNoTracking()
            .Where(session => session.Key == key && session.ExpiresAt > now)
            .Select(session => session.Ticket)
            .SingleOrDefaultAsync(cancellationToken);
        return protectedTicket is null ? null : _format.Unprotect(protectedTicket, key);
    }

    public Task RemoveAsync(string key) => RemoveAsync(key, CancellationToken.None);

    public async Task RemoveAsync(string key, CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<TContext>().Set<SessionRow>()
            .Where(session => session.Key == key)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private static DateTimeOffset ExpiryOf(AuthenticationTicket ticket) =>
        ticket.Properties.ExpiresUtc
        ?? throw new InvalidOperationException("The session's ticket has no expiry. The cookie handler sets it from SignIn:IdleTimeout.");
}

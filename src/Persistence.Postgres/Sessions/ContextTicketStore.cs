using System.Buffers.Text;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Persistence.Postgres.Sessions;

/// <summary>
/// Keeps the cookie handler's sessions as rows of <typeparamref name="TContext"/>'s sessions table, so the cookie holds
/// only a random key, and a session ended here is ended in every browser that holds a copy. Each call works in a scope
/// of its own, so it never saves the changes a request's own context is tracking.
/// </summary>
internal sealed class ContextTicketStore<TContext> : ITicketStore
    where TContext : DbContext
{
    /// <summary>The data protection purpose the tickets are protected under.</summary>
    public const string Purpose = "Meadowlark.Foundation.Persistence.Postgres.Sessions";

    private const int KeyBytes = 32;

    private readonly IServiceScopeFactory _scopes;
    private readonly TicketDataFormat _format;
    private readonly TimeProvider _time;

    public ContextTicketStore(IServiceScopeFactory scopes, IDataProtectionProvider protection, TimeProvider time)
    {
        _scopes = scopes;
        _format = new TicketDataFormat(protection.CreateProtector(Purpose));
        _time = time;
    }

    /// <summary>Who a ticket's session belongs to: their <c>NameIdentifier</c> claim, else their <c>Name</c>.</summary>
    internal static string? PersonOf(ClaimsPrincipal principal) =>
        principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? principal.Identity?.Name;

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
            Ticket = _format.Protect(ticket),
            ExpiresAt = ExpiryOf(ticket),
        });
        await context.SaveChangesAsync(cancellationToken);
        return key;
    }

    public Task RenewAsync(string key, AuthenticationTicket ticket) => RenewAsync(key, ticket, CancellationToken.None);

    // An update, never an insert: renewing a session that has been ended must not bring it back. The person is set again
    // too, since the cookie handler renews the session a request already carries when someone else signs in on it.
    public async Task RenewAsync(string key, AuthenticationTicket ticket, CancellationToken cancellationToken)
    {
        var person = PersonOf(ticket.Principal);
        var protectedTicket = _format.Protect(ticket);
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
        return protectedTicket is null ? null : _format.Unprotect(protectedTicket);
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
        ?? throw new InvalidOperationException("A session to keep has no expiry; the cookie handler gives each one, from SignIn:IdleTimeout.");
}

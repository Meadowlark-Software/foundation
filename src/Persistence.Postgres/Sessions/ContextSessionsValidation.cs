using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Persistence.Postgres.Sessions;

/// <summary>
/// Fails at startup when <typeparamref name="TContext"/>'s model has no sessions table, which otherwise fails only at the
/// first sign-in, with an error naming a type the consumer cannot see.
/// </summary>
internal sealed class ContextSessionsValidation<TContext> : IValidateOptions<CookieAuthenticationOptions>
    where TContext : DbContext
{
    private readonly IServiceScopeFactory _scopes;

    public ContextSessionsValidation(IServiceScopeFactory scopes)
    {
        _scopes = scopes;
    }

    public ValidateOptionsResult Validate(string? name, CookieAuthenticationOptions options)
    {
        if (name != CookieAuthenticationDefaults.AuthenticationScheme)
        {
            return ValidateOptionsResult.Skip;
        }

        using var scope = _scopes.CreateScope();
        var context = typeof(TContext).Name;
        return scope.ServiceProvider.GetRequiredService<TContext>().Model.FindEntityType(typeof(SessionRow)) is null
            ? ValidateOptionsResult.Fail(
                $"AddPostgresSessions<{context}>() keeps the sessions in {context}, but its model has no sessions table; "
                + $"expected modelBuilder.{nameof(SessionModelBuilderExtensions.HasSessions)}() in {context}.OnModelCreating, "
                + "and a migration that adds the table.")
            : ValidateOptionsResult.Success;
    }
}

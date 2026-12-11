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

        return ContextTables.Validate<TContext>(
            _scopes, typeof(SessionRow), "AddPostgresSessions", "sessions", "sessions", nameof(SessionModelBuilderExtensions.HasSessions));
    }
}

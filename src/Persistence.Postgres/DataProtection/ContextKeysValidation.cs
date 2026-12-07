using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Persistence.Postgres.DataProtection;

/// <summary>
/// Fails at startup when <typeparamref name="TContext"/>'s model has no keys table, which otherwise fails only at the
/// first read of the key ring, with an error naming a type the consumer cannot see.
/// </summary>
internal sealed class ContextKeysValidation<TContext> : IValidateOptions<KeyManagementOptions>
    where TContext : DbContext
{
    private readonly IServiceScopeFactory _scopes;

    public ContextKeysValidation(IServiceScopeFactory scopes)
    {
        _scopes = scopes;
    }

    public ValidateOptionsResult Validate(string? name, KeyManagementOptions options)
    {
        using var scope = _scopes.CreateScope();
        var context = typeof(TContext).Name;
        return scope.ServiceProvider.GetRequiredService<TContext>().Model.FindEntityType(typeof(DataProtectionKeyRow)) is null
            ? ValidateOptionsResult.Fail(
                $"AddPostgresDataProtection<{context}>() keeps the data protection keys in {context}, but its model has no keys table; "
                + $"expected modelBuilder.{nameof(DataProtectionModelBuilderExtensions.HasDataProtectionKeys)}() in {context}.OnModelCreating, "
                + "and a migration that adds the table.")
            : ValidateOptionsResult.Success;
    }
}

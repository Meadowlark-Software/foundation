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

    public ValidateOptionsResult Validate(string? name, KeyManagementOptions options) =>
        ContextTables.Validate<TContext>(
            _scopes, typeof(DataProtectionKeyRow), "AddPostgresDataProtection", "data protection keys", "keys", nameof(DataProtectionModelBuilderExtensions.HasDataProtectionKeys));
}

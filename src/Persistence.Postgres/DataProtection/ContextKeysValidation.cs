using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Persistence.Postgres.DataProtection;

/// <summary>Provides a startup check that <typeparamref name="TContext"/>'s model has the data protection keys table.</summary>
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

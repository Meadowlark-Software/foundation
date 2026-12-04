using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Persistence.Postgres.DataProtection;

/// <summary>
/// Keeps ASP.NET's data protection keys as rows of <typeparamref name="TContext"/>'s keys table, so every process of a
/// service reads the keys any of them made. ASP.NET reads them when it starts and about once a day after, and writes one
/// when it makes a key, so the calls block rather than wait.
/// </summary>
internal sealed class ContextXmlRepository<TContext> : IXmlRepository
    where TContext : DbContext
{
    private readonly IServiceScopeFactory _scopes;

    public ContextXmlRepository(IServiceScopeFactory scopes)
    {
        _scopes = scopes;
    }

    public IReadOnlyCollection<XElement> GetAllElements()
    {
        using var scope = _scopes.CreateScope();
        var rows = scope.ServiceProvider.GetRequiredService<TContext>().Set<DataProtectionKeyRow>()
            .AsNoTracking()
            .OrderBy(key => key.Id)
            .Select(key => key.Xml)
            .ToList();
        return [.. rows.Select(xml => XElement.Parse(xml))];
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        using var scope = _scopes.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        context.Add(new DataProtectionKeyRow { FriendlyName = friendlyName, Xml = element.ToString(SaveOptions.DisableFormatting) });
        context.SaveChanges();
    }
}

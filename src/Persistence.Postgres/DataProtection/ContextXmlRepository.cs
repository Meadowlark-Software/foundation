using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Persistence.Postgres.DataProtection;

/// <summary>Provides an <see cref="IXmlRepository"/> that stores data protection keys in <typeparamref name="TContext"/>'s keys table.</summary>
/// <remarks>The calls are synchronous because ASP.NET calls them rarely: at startup, about once a day, and when it makes a key.</remarks>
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

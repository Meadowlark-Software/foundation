using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace Meadowlark.Foundation.Persistence.Postgres.DataProtection;

/// <summary>Provides an <see cref="IXmlRepository"/> that keeps keys in memory, for the build that writes the OpenAPI document.</summary>
/// <remarks>That build has no database and protects nothing read later. ASP.NET's own in-memory repository is internal.</remarks>
internal sealed class MemoryXmlRepository : IXmlRepository
{
    private readonly Lock _lock = new();
    private readonly List<XElement> _elements = [];

    public IReadOnlyCollection<XElement> GetAllElements()
    {
        lock (_lock)
        {
            return [.. _elements.Select(element => new XElement(element))];
        }
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        lock (_lock)
        {
            _elements.Add(new XElement(element));
        }
    }
}

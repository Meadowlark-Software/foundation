using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace Meadowlark.Foundation.Persistence.Postgres.DataProtection;

/// <summary>
/// Keeps data protection keys for the life of the process only, for the build that writes an API's OpenAPI document,
/// which protects nothing anyone reads later and has no database to keep them in.
/// </summary>
/// <remarks>ASP.NET's own in-memory repository is internal.</remarks>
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

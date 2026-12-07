using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace Meadowlark.Starling.Host.Persistence;

// Keeps data protection keys for the life of the process only, for the build that writes the OpenAPI document, which
// protects nothing anyone reads later. ASP.NET's own in-memory repository is internal.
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

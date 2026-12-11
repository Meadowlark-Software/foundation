using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace Meadowlark.Foundation.DataProtection.Azure.Tests;

// Stands in for a table.
internal sealed class MemoryKeys : IXmlRepository
{
    private readonly List<XElement> _elements = [];

    public IReadOnlyCollection<XElement> GetAllElements() => [.. _elements.Select(element => new XElement(element))];

    public void StoreElement(XElement element, string friendlyName) => _elements.Add(new XElement(element));
}

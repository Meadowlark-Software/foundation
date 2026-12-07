using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

/// <summary>A key store held in memory, standing in for the one a service kept its keys in before Postgres.</summary>
internal sealed class MemoryXmlStore : IXmlRepository
{
    private readonly List<XElement> _elements = [];

    public IReadOnlyCollection<XElement> GetAllElements() => [.. _elements.Select(element => new XElement(element))];

    public void StoreElement(XElement element, string friendlyName) => _elements.Add(new XElement(element));
}

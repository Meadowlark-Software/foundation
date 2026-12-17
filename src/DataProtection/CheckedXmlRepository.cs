using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>Represents a key store that checks the <c>DataProtection</c> settings before each read or write.</summary>
/// <remarks>
/// A deployment with unusable settings fails when it first uses the keys, naming the setting, rather than reading or
/// storing them unencrypted.
/// </remarks>
internal sealed class CheckedXmlRepository : IXmlRepository
{
    private readonly IXmlRepository _inner;
    private readonly KeyProtectionCheck _check;

    public CheckedXmlRepository(IXmlRepository inner, KeyProtectionCheck check)
    {
        _inner = inner;
        _check = check;
    }

    public IReadOnlyCollection<XElement> GetAllElements()
    {
        _check.Chosen();
        return _inner.GetAllElements();
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        _check.Chosen();
        _inner.StoreElement(element, friendlyName);
    }
}

using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// A <see cref="CheckedXmlRepository"/> over a store that can delete keys, which ASP.NET only offers when the store it is
/// given can, so the wrapper must say so too.
/// </summary>
internal sealed class CheckedDeletableXmlRepository : IDeletableXmlRepository
{
    private readonly IDeletableXmlRepository _inner;
    private readonly CheckedXmlRepository _checked;
    private readonly KeyProtectionCheck _check;

    public CheckedDeletableXmlRepository(IDeletableXmlRepository inner, KeyProtectionCheck check)
    {
        _inner = inner;
        _checked = new CheckedXmlRepository(inner, check);
        _check = check;
    }

    public IReadOnlyCollection<XElement> GetAllElements() => _checked.GetAllElements();

    public void StoreElement(XElement element, string friendlyName) => _checked.StoreElement(element, friendlyName);

    public bool DeleteElements(Action<IReadOnlyCollection<IDeletableElement>> chooseElements)
    {
        _check.Chosen();
        return _inner.DeleteElements(chooseElements);
    }
}

using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>Represents a <see cref="CheckedXmlRepository"/> over a store that can delete keys.</summary>
/// <remarks>ASP.NET deletes keys only when the store implements <see cref="IDeletableXmlRepository"/>, so the wrapper must too.</remarks>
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

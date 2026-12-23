using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Keeps the keys that session cookies are signed with in the <see cref="Safe"/>, so that a restart signs nobody out.</summary>
internal sealed class SafeKeys : IXmlRepository
{
    private readonly IActors _actors;

    public SafeKeys(IActors actors)
    {
        _actors = actors;
    }

    private IKeyedActorRef<SafeMessage> Kept => _actors.Get(SafeMessage.Kind, HouseholdId.Home);

    public IReadOnlyCollection<XElement> GetAllElements() =>
        [.. Wait(async () => (await Kept.GetKeysAsync(CancellationToken.None)).Require()).Select(XElement.Parse)];

    public void StoreElement(XElement element, string friendlyName) => Wait(async () =>
    {
        (await Kept.KeepKeyAsync(element.ToString(SaveOptions.DisableFormatting), CancellationToken.None)).Require();
        return true;
    });

    // ASP.NET asks for keys only a few times a day, and has no way to wait for them.
    private static T Wait<T>(Func<Task<T>> ask) => Task.Run(ask).GetAwaiter().GetResult();
}

using Meadowlark.Foundation.Web.Sessions;

namespace Meadowlark.Foundation.Web.Testing;

/// <summary>Represents a record of each person signed out everywhere, for <see cref="ApiSite.SignedOutEverywhere"/>.</summary>
internal sealed class RecordedSignOuts : IPersonSignOuts
{
    private readonly List<string> _people = [];

    public IReadOnlyList<string> People
    {
        get
        {
            lock (_people)
            {
                return [.. _people];
            }
        }
    }

    public Task SignOutEverywhereAsync(string person, CancellationToken cancellationToken)
    {
        lock (_people)
        {
            _people.Add(person);
        }

        return Task.CompletedTask;
    }
}

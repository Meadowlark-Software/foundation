using System.Globalization;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Adds up what was packed on a day, and keeps which box packed last, and when, neither of which is in the event.</summary>
internal sealed partial class Day : IActor<DayMessage>, IStateful<DayState>, IProjection<BoxEvent, string>
{
    public DayState State { get; private set; } = new(0, null, null);

    public static string NameOf(DateTimeOffset time) => time.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static IEnumerable<string> KeysOf(BoxEvent given, EventInfo<string> info) => [NameOf(info.PublishedAt)];

    private void Handle(BoxEvent given, EventInfo<string> info) => State = given switch
    {
        Packed packed => new DayState(State.Sum + packed.Count, info.Key, info.PublishedAt),
        Emptied => State,
    };

    private DayState Handle(GetDay request) => State;
}

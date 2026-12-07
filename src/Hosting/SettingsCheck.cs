namespace Meadowlark.Foundation.Hosting;

/// <summary>
/// Collects what is wrong with a section's settings, each named by its configuration key, such as
/// <c>Market:ScanIntervalMinutes</c>, so one start names every mistake at once.
/// </summary>
public sealed class SettingsCheck
{
    private readonly string _prefix;
    private readonly List<string> _problems;

    internal SettingsCheck(string prefix)
        : this(prefix, [])
    {
    }

    private SettingsCheck(string prefix, List<string> problems)
    {
        _prefix = prefix;
        _problems = problems;
    }

    /// <summary>What is wrong so far, each as <c>&lt;key&gt; must be &lt;expected&gt;</c>.</summary>
    internal IReadOnlyList<string> Problems => _problems;

    /// <summary>
    /// Records that <paramref name="setting"/>, a property's name such as <c>nameof(ScanIntervalMinutes)</c>, must be
    /// <paramref name="expected"/>, such as <c>"at least 5, because the source keeps orders for five minutes"</c>, unless
    /// <paramref name="holds"/>.
    /// </summary>
    public SettingsCheck Require(bool holds, string setting, string expected)
    {
        if (!holds)
        {
            _problems.Add($"{_prefix}:{setting} must be {expected}");
        }

        return this;
    }

    /// <summary>
    /// Checks <paramref name="settings"/>, held in <paramref name="setting"/>, as their own <see cref="ICheckedSettings.Check"/>
    /// says, with their keys under it, such as <c>Market:Sweep:IntervalMinutes</c>. Null is left alone.
    /// </summary>
    public SettingsCheck Within(string setting, ICheckedSettings? settings)
    {
        settings?.Check(new SettingsCheck($"{_prefix}:{setting}", _problems));
        return this;
    }

    /// <summary>
    /// Checks each of <paramref name="items"/>, held in the list <paramref name="setting"/>, as its own
    /// <see cref="ICheckedSettings.Check"/> says, with its keys under its index, such as <c>Market:Locations:0:Name</c>.
    /// </summary>
    public SettingsCheck Each<TItem>(string setting, IEnumerable<TItem> items)
        where TItem : ICheckedSettings
    {
        var index = 0;
        foreach (var item in items)
        {
            item.Check(new SettingsCheck($"{_prefix}:{setting}:{index}", _problems));
            index++;
        }

        return this;
    }
}

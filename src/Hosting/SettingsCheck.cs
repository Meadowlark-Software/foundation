using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.Hosting;

/// <summary>
/// Collects what is wrong with a section's settings, each named by its configuration key, such as
/// <c>Market:ScanIntervalMinutes</c>, so one start names every mistake at once.
/// </summary>
public sealed class SettingsCheck
{
    private readonly string _prefix;
    private readonly List<string> _problems;

    /// <summary>Starts a check of <paramref name="section"/>, such as <c>Market</c> or <c>SignIn:OpenId</c>.</summary>
    public SettingsCheck(string section)
        : this(section, [])
    {
    }

    private SettingsCheck(string prefix, List<string> problems)
    {
        _prefix = prefix;
        _problems = problems;
    }

    /// <summary>What is wrong so far, each as <c>&lt;key&gt; must be &lt;expected&gt;</c>.</summary>
    public IReadOnlyList<string> Problems => _problems;

    /// <summary>
    /// Records each key of the section in <paramref name="configuration"/> that no property of
    /// <paramref name="readers"/> reads, at any depth, as <c>&lt;key&gt; is not a setting &lt;reader&gt; reads</c>:
    /// binding would ignore it without a word, such as a misspelled limit. A list's items and a dictionary's values are
    /// checked by what they hold; a property of type <see cref="IConfiguration"/> takes any keys.
    /// </summary>
    [RequiresUnreferencedCode("Reads the public properties of the settings' types and of the types they hold.")]
    public SettingsCheck RejectUnknownKeys(IConfiguration configuration, params Type[] readers)
    {
        var names = string.Join(" or ", readers.Select(reader => reader.Name));
        _problems.AddRange(SettingsKeys.Unknown(configuration.GetSection(_prefix), readers).Select(key => $"{key} is not a setting {names} reads"));
        return this;
    }

    /// <summary>
    /// Records each value of <paramref name="settings"/> that breaks a data annotation on its property, and, when they
    /// are <see cref="ICheckedSettings"/>, each problem their own <see cref="ICheckedSettings.Check"/> records.
    /// </summary>
    [RequiresUnreferencedCode("Reads the data annotations of the settings' properties.")]
    public SettingsCheck Validate(object settings)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(settings, new ValidationContext(settings), results, validateAllProperties: true);
        _problems.AddRange(results.SelectMany(result => result.MemberNames.DefaultIfEmpty(string.Empty), (result, member) =>
            $"{_prefix}{(member.Length == 0 ? string.Empty : ":" + member)}: {result.ErrorMessage}"));
        (settings as ICheckedSettings)?.Check(this);
        return this;
    }

    /// <summary>
    /// Throws when any of <paramref name="checks"/> recorded a problem, naming every one, so a host that reads several
    /// sections names every mistake in all of them at once.
    /// </summary>
    /// <exception cref="InvalidOperationException">A check recorded a problem.</exception>
    public static void ThrowIfAny(params SettingsCheck[] checks)
    {
        SettingsCheck[] wrong = [.. checks.Where(check => check._problems.Count > 0)];
        if (wrong.Length == 0)
        {
            return;
        }

        string[] sections = [.. wrong.Select(check => check._prefix).Distinct(StringComparer.Ordinal)];
        var named = sections.Length == 1 ? sections[0] : $"{string.Join(", ", sections[..^1])} and {sections[^1]}";
        throw new InvalidOperationException(
            $"The {named} settings are wrong, so the host does not start: {string.Join("; ", wrong.SelectMany(check => check._problems).Distinct(StringComparer.Ordinal))}.");
    }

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

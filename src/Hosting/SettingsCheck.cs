using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.Hosting;

/// <summary>Represents a check that collects the problems in a section's settings, each named by its configuration key.</summary>
/// <remarks>Problems are collected rather than thrown, so one failed start reports every mistake.</remarks>
public sealed class SettingsCheck
{
    private readonly string _prefix;
    private readonly List<string> _problems;

    /// <summary>Initializes a new instance of the <see cref="SettingsCheck"/> class.</summary>
    /// <param name="section">The configuration section to check, such as <c>Market</c> or <c>SignIn:OpenId</c>.</param>
    public SettingsCheck(string section)
        : this(section, [])
    {
    }

    private SettingsCheck(string prefix, List<string> problems)
    {
        _prefix = prefix;
        _problems = problems;
    }

    /// <summary>Gets the problems recorded so far, such as <c>Market:ScanIntervalMinutes must be at least 5</c>.</summary>
    public IReadOnlyList<string> Problems => [.. _problems];

    /// <summary>
    /// Records each key in the section that no property of <paramref name="readers"/> reads, and each list or dictionary
    /// that is a single value, at any depth.
    /// </summary>
    /// <param name="configuration">The configuration that contains the section.</param>
    /// <param name="readers">The settings types that read the section.</param>
    /// <returns>This check.</returns>
    /// <remarks>
    /// Binding silently ignores both, such as a misspelled key, or <c>Hosts=a</c> in place of <c>Hosts:0=a</c>. An empty
    /// value is an empty list. A list's items and a dictionary's values are checked
    /// against their type; a property of type <see cref="IConfiguration"/> accepts any keys.
    /// </remarks>
    [RequiresUnreferencedCode("Reads the public properties of the settings' types and of the types they hold.")]
    public SettingsCheck RejectUnknownKeys(IConfiguration configuration, params Type[] readers)
    {
        _problems.AddRange(SettingsKeys.Problems(configuration.GetSection(_prefix), readers));
        return this;
    }

    /// <summary>
    /// Records a problem for each key of the section that no property of a plain settings type reads, and for each list
    /// that is a single value.
    /// </summary>
    /// <typeparam name="TSettings">The settings type, as <see cref="PlainSettings.Bind{TSettings}"/> takes it.</typeparam>
    /// <param name="configuration">The configuration that holds the section.</param>
    /// <param name="others">The keys of the section that something else reads, such as <c>OpenId</c>.</param>
    /// <returns>This check, for chaining.</returns>
    /// <exception cref="NotSupportedException">A property of <typeparamref name="TSettings"/> is not plain.</exception>
    /// <remarks>This also works in an app published with trimming or native AOT.</remarks>
    public SettingsCheck RejectUnknownKeys<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TSettings>(
        IConfiguration configuration, params string[] others)
        where TSettings : class
    {
        var properties = PlainSettings.Properties<TSettings>();
        var known = properties.Select(property => property.Name).Concat(others).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var lists = properties.Where(property => property.PropertyType == typeof(IReadOnlyList<string>))
            .Select(property => property.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _problems.AddRange(configuration.GetSection(_prefix).GetChildren()
            .Select(child => known.Contains(child.Key)
                ? lists.Contains(child.Key) ? SettingsKeys.SingleValue(child) : null
                : SettingsKeys.Unread(child, typeof(TSettings).Name))
            .OfType<string>());
        return this;
    }

    /// <summary>
    /// Records each value that fails a data annotation on its property and, if <paramref name="settings"/> implements
    /// <see cref="ICheckedSettings"/>, each problem its <see cref="ICheckedSettings.Check"/> records.
    /// </summary>
    /// <param name="settings">The settings to validate.</param>
    /// <returns>This check.</returns>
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

    /// <summary>Throws an exception that lists every problem if any of the checks recorded one.</summary>
    /// <param name="checks">The checks to inspect, such as one for each section a host reads.</param>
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
            $"The {named} settings are invalid: {string.Join("; ", wrong.SelectMany(check => check._problems).Distinct(StringComparer.Ordinal))}.");
    }

    /// <summary>Records a problem with a setting if a condition is not met.</summary>
    /// <param name="holds"><see langword="true"/> if the value is valid; otherwise, <see langword="false"/>.</param>
    /// <param name="setting">The property's name, such as <c>nameof(ScanIntervalMinutes)</c>.</param>
    /// <param name="expected">What the value must be, such as <c>"at least 5"</c>.</param>
    /// <returns>This check.</returns>
    public SettingsCheck Require(bool holds, string setting, string expected)
    {
        if (!holds)
        {
            _problems.Add($"{_prefix}:{setting} must be {expected}");
        }

        return this;
    }

    /// <summary>Checks nested settings with their own <see cref="ICheckedSettings.Check"/>, naming their keys under the property.</summary>
    /// <param name="setting">The property's name, such as <c>nameof(Sweep)</c>.</param>
    /// <param name="settings">The nested settings, or <see langword="null"/> to check nothing.</param>
    /// <returns>This check.</returns>
    /// <remarks>A problem names its key in full, such as <c>Market:Sweep:IntervalMinutes</c>.</remarks>
    public SettingsCheck Within(string setting, ICheckedSettings? settings)
    {
        settings?.Check(new SettingsCheck($"{_prefix}:{setting}", _problems));
        return this;
    }

    /// <summary>Checks each item of a list with its own <see cref="ICheckedSettings.Check"/>, naming its keys under its index.</summary>
    /// <typeparam name="TItem">The type of the items.</typeparam>
    /// <param name="setting">The list property's name, such as <c>nameof(Locations)</c>.</param>
    /// <param name="items">The items to check.</param>
    /// <returns>This check.</returns>
    /// <remarks>A problem names its key in full, such as <c>Market:Locations:0:Name</c>.</remarks>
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

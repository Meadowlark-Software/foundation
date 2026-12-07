using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.Hosting;

/// <summary>
/// Reads and checks a section of settings as <c>AddSettings</c> does, without registering them: for code that has the
/// configuration but no builder, settings read more than once, and tests of the settings themselves.
/// </summary>
public static class SettingsReader
{
    /// <summary>
    /// Binds <paramref name="section"/> of <paramref name="configuration"/>, such as <c>Market</c>, to
    /// <typeparamref name="TSettings"/>, whose defaults stand for anything the section leaves out, and checks the result.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The section holds a key no property reads, at any depth; a value breaks a data annotation on its property; or
    /// <see cref="ICheckedSettings.Check"/> says a value is wrong. The message names each mistake by its configuration key.
    /// </exception>
    [RequiresUnreferencedCode("Binds the settings from configuration by reflection, as ConfigurationBinder does.")]
    public static TSettings Read<TSettings>(IConfiguration configuration, string section)
        where TSettings : class, new() =>
        Read<TSettings>(configuration, section, settings => settings);

    /// <summary>
    /// Reads the settings as <see cref="Read{TSettings}(IConfiguration, string)"/> does, with the settings
    /// <paramref name="configure"/> returns from those bound, such as <c>market =&gt; market with { ScanIntervalMinutes = 10 }</c>;
    /// the result is checked as configuration alone would be.
    /// </summary>
    /// <exception cref="InvalidOperationException">The settings are wrong; the message names each key.</exception>
    [RequiresUnreferencedCode("Binds the settings from configuration by reflection, as ConfigurationBinder does.")]
    public static TSettings Read<TSettings>(IConfiguration configuration, string section, Func<TSettings, TSettings> configure)
        where TSettings : class, new()
    {
        var bound = configuration.GetSection(section);
        var settings = configure(bound.Get<TSettings>() ?? new TSettings());
        List<string> problems =
        [
            .. SettingsKeys.Unknown(bound, typeof(TSettings)).Select(key => $"{key} is not a setting {typeof(TSettings).Name} reads"),
            .. ProblemsOf(settings, section),
        ];
        if (problems.Count > 0)
        {
            throw new InvalidOperationException($"The {section} settings are wrong, so the host does not start: {string.Join("; ", problems)}.");
        }

        return settings;
    }

    /// <summary>
    /// What is wrong with <paramref name="settings"/>, read from <paramref name="section"/>: each value that breaks a data
    /// annotation on its property, and each problem <see cref="ICheckedSettings.Check"/> records, named by its key, such as
    /// <c>Market:ScanIntervalMinutes must be at least 5</c>. Empty when nothing is. For a test of settings made in code;
    /// it cannot see keys no property reads, which only configuration has.
    /// </summary>
    [RequiresUnreferencedCode("Reads the data annotations of the settings' properties.")]
    public static IReadOnlyList<string> ProblemsOf(object settings, string section)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(settings, new ValidationContext(settings), results, validateAllProperties: true);
        List<string> problems =
        [
            .. results.SelectMany(result => result.MemberNames.DefaultIfEmpty(string.Empty), (result, member) =>
                $"{section}{(member.Length == 0 ? string.Empty : ":" + member)}: {result.ErrorMessage}"),
        ];
        if (settings is ICheckedSettings checkedSettings)
        {
            var check = new SettingsCheck(section);
            checkedSettings.Check(check);
            problems.AddRange(check.Problems);
        }

        return problems;
    }
}

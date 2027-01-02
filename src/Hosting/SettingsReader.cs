using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.Hosting;

/// <summary>Provides methods that read and check settings as <c>AddSettings</c> does, without registering them.</summary>
/// <remarks>Use it for code that has the configuration but no builder, settings read more than once, and tests of settings.</remarks>
public static class SettingsReader
{
    /// <summary>Binds a configuration section to settings and checks them.</summary>
    /// <typeparam name="TSettings">The settings type, whose property defaults apply to values the section omits.</typeparam>
    /// <param name="configuration">The configuration to read.</param>
    /// <param name="section">The section to bind, such as <c>Market</c>.</param>
    /// <returns>The bound settings.</returns>
    /// <exception cref="InvalidOperationException">
    /// The section contains a key no property reads, or a single value for a list, at any depth; a value fails a data annotation; or
    /// <see cref="ICheckedSettings.Check"/> records a problem. The message names each problem by its configuration key.
    /// </exception>
    [RequiresUnreferencedCode("Binds the settings from configuration by reflection, as ConfigurationBinder does.")]
    [RequiresDynamicCode("Binds the settings from configuration by reflection, as ConfigurationBinder does.")]
    public static TSettings Read<TSettings>(IConfiguration configuration, string section)
        where TSettings : class, new() =>
        Read<TSettings>(configuration, section, settings => settings);

    /// <summary>Binds a configuration section to settings, applies changes in code, and checks the result.</summary>
    /// <typeparam name="TSettings">The settings type, whose property defaults apply to values the section omits.</typeparam>
    /// <param name="configuration">The configuration to read.</param>
    /// <param name="section">The section to bind, such as <c>Market</c>.</param>
    /// <param name="configure">
    /// A function that returns the settings to use from those bound, such as
    /// <c>market =&gt; market with { ScanIntervalMinutes = 10 }</c>.
    /// </param>
    /// <returns>The settings <paramref name="configure"/> returned.</returns>
    /// <exception cref="InvalidOperationException">
    /// The settings are invalid, as for <see cref="Read{TSettings}(IConfiguration, string)"/>.
    /// </exception>
    [RequiresUnreferencedCode("Binds the settings from configuration by reflection, as ConfigurationBinder does.")]
    [RequiresDynamicCode("Binds the settings from configuration by reflection, as ConfigurationBinder does.")]
    public static TSettings Read<TSettings>(IConfiguration configuration, string section, Func<TSettings, TSettings> configure)
        where TSettings : class, new()
    {
        var settings = configure(configuration.GetSection(section).Get<TSettings>() ?? new TSettings());
        SettingsCheck.ThrowIfAny(new SettingsCheck(section).RejectUnknownKeys(configuration, typeof(TSettings)).Validate(settings));
        return settings;
    }

    /// <summary>Gets the problems with settings created in code, for tests.</summary>
    /// <param name="settings">The settings to check.</param>
    /// <param name="section">The section the settings are read from, used to name each key.</param>
    /// <returns>
    /// Each value that fails a data annotation and each problem <see cref="ICheckedSettings.Check"/> records, such as
    /// <c>Market:ScanIntervalMinutes must be at least 5</c>; or an empty list if there are none.
    /// </returns>
    /// <remarks>Unknown keys are not reported, because only configuration has them.</remarks>
    [RequiresUnreferencedCode("Reads the data annotations of the settings' properties.")]
    public static IReadOnlyList<string> ProblemsOf(object settings, string section) => new SettingsCheck(section).Validate(settings).Problems;
}

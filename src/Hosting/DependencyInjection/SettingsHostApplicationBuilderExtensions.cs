using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Hosting.DependencyInjection;

/// <summary>Registers a service's own settings, read from a section of its configuration and checked as the host starts.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class SettingsHostApplicationBuilderExtensions
{
    /// <summary>
    /// Binds <paramref name="section"/>, such as <c>Market</c>, to <typeparamref name="TSettings"/>, a record whose
    /// properties have the defaults the service runs with, so a section left out keeps them all; checks the result; and
    /// registers it as a singleton, which it also returns, for the composition root to read as it registers the rest.
    /// </summary>
    /// <remarks>
    /// The host stops, with one message naming each mistake by its configuration key, when the section holds a key no
    /// property reads, at any depth, such as a misspelled one, which binding would ignore without a word; when a value
    /// breaks a data annotation on its property, such as <c>[Range(1, 60)]</c> or <c>[Required]</c>; or when
    /// <see cref="ICheckedSettings.Check"/>, for settings that implement it, says a value is wrong.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The settings are wrong, as the remarks say; the message names each key.</exception>
    [RequiresUnreferencedCode("Binds the settings from configuration by reflection, as ConfigurationBinder does.")]
    public static TSettings AddSettings<TSettings>(this IHostApplicationBuilder builder, string section)
        where TSettings : class, new() =>
        builder.AddSettings<TSettings>(section, settings => settings);

    /// <summary>
    /// Binds, checks and registers the settings as <see cref="AddSettings{TSettings}(IHostApplicationBuilder, string)"/>
    /// does, with the settings <paramref name="configure"/> returns from those bound from <paramref name="section"/>,
    /// such as <c>market =&gt; market with { ScanIntervalMinutes = 10 }</c>. A value it sets wins over configuration; one it
    /// leaves keeps what configuration says; the result is checked as configuration alone would be.
    /// </summary>
    /// <exception cref="InvalidOperationException">The settings are wrong; the message names each key.</exception>
    [RequiresUnreferencedCode("Binds the settings from configuration by reflection, as ConfigurationBinder does.")]
    public static TSettings AddSettings<TSettings>(this IHostApplicationBuilder builder, string section, Func<TSettings, TSettings> configure)
        where TSettings : class, new()
    {
        if (builder.Services.Any(descriptor => descriptor.ServiceType == typeof(TSettings)))
        {
            throw new InvalidOperationException($"{typeof(TSettings).Name} is already registered; call AddSettings once for each settings type.");
        }

        var settings = SettingsReader.Read(builder.Configuration, section, configure);
        builder.Services.AddSingleton(settings);
        return settings;
    }
}

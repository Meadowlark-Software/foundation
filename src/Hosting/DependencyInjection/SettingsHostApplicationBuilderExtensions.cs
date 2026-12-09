using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Hosting.DependencyInjection;

/// <summary>
/// Registers a service's own settings, read from a section of its configuration and checked as the host starts, and
/// adds a developer's own settings file to that configuration.
/// </summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class SettingsHostApplicationBuilderExtensions
{
    /// <summary>
    /// The file <see cref="AddLocalSettings"/> reads, beside the host's other settings files in its content root.
    /// </summary>
    public const string LocalSettingsFileName = "appsettings.Local.json";

    /// <summary>
    /// In Development only, reads <see cref="LocalSettingsFileName"/> from the content root: a developer's own values for
    /// their machine, such as a job switched off, kept out of source control so they are not everyone's Development.
    /// It overrides <c>appsettings.json</c> and <c>appsettings.Development.json</c>, and user secrets, environment
    /// variables and the command line override it. A missing file is fine, and in any other environment nothing changes.
    /// Calling it twice adds the file once.
    /// </summary>
    /// <remarks>
    /// The file is read once, as the host starts; a change takes a restart. It belongs in the repository's
    /// <c>.gitignore</c>, and out of what <c>dotnet publish</c> copies.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// In Development, the configuration does not read <c>appsettings.Development.json</c>, as a builder made with its
    /// defaults turned off does not, so there is no place where the file would override the tracked settings and
    /// nothing else.
    /// </exception>
    public static IHostApplicationBuilder AddLocalSettings(this IHostApplicationBuilder builder)
    {
        if (!builder.Environment.IsDevelopment())
        {
            return builder;
        }

        var sources = builder.Configuration.Sources;
        if (sources.Any(source => source is JsonConfigurationSource { Path: LocalSettingsFileName }))
        {
            return builder;
        }

        var environmentFile = $"appsettings.{builder.Environment.EnvironmentName}.json";
        var environmentIndex = -1;
        for (var index = 0; index < sources.Count; index++)
        {
            if (sources[index] is JsonConfigurationSource json && string.Equals(json.Path, environmentFile, StringComparison.Ordinal))
            {
                environmentIndex = index;
            }
        }

        if (environmentIndex < 0)
        {
            throw new InvalidOperationException(
                $"{LocalSettingsFileName} goes straight after {environmentFile}, but the configuration does not read {environmentFile}; " +
                "build the host with its default configuration sources.");
        }

        // Straight after the environment's file, not at the end, so user secrets and environment variables still win.
        sources.Insert(environmentIndex + 1, new JsonConfigurationSource
        {
            Path = LocalSettingsFileName,
            Optional = true,
            ReloadOnChange = false,
            FileProvider = builder.Environment.ContentRootFileProvider,
        });
        return builder;
    }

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

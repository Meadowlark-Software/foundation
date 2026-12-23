using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Hosting.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register checked settings and add a developer's local settings file.</summary>
public static class SettingsHostApplicationBuilderExtensions
{
    /// <summary>The name of the file <see cref="AddLocalSettings"/> reads from the content root.</summary>
    public const string LocalSettingsFileName = "appsettings.Local.json";

    /// <summary>
    /// Adds <see cref="LocalSettingsFileName"/> from the content root to the configuration in the Development environment,
    /// for a developer's own settings.
    /// </summary>
    /// <param name="builder">The host application builder.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// The file overrides <c>appsettings.json</c>, <c>appsettings.Development.json</c>,
    /// <c>{ApplicationName}.settings.json</c>, and its Development file; user secrets, environment variables, and the
    /// command line override it. If the builder reads none of those files, the local file is added last. The file is
    /// optional, and calling this method more than once adds it once. In other environments this method does nothing.
    /// </para>
    /// <para>
    /// The file is reloaded on change unless <c>hostBuilder:reloadConfigOnChange</c> is <see langword="false"/>. Exclude it
    /// from source control and from <c>dotnet publish</c>, and call this method before <c>AddSettings</c>.
    /// </para>
    /// </remarks>
    public static IHostApplicationBuilder AddLocalSettings(this IHostApplicationBuilder builder)
    {
        var environment = builder.Environment;
        if (!environment.IsDevelopment())
        {
            return builder;
        }

        var sources = builder.Configuration.Sources;
        if (sources.Any(source => source is JsonConfigurationSource { Path: LocalSettingsFileName }))
        {
            return builder;
        }

        string[] trackedFiles =
        [
            "appsettings.json",
            $"appsettings.{environment.EnvironmentName}.json",
            $"{environment.ApplicationName}.settings.json",
            $"{environment.ApplicationName}.settings.{environment.EnvironmentName}.json",
        ];
        var lastTracked = -1;
        for (var index = 0; index < sources.Count; index++)
        {
            if (sources[index] is JsonConfigurationSource { Path: { } path } && trackedFiles.Contains(path, StringComparer.Ordinal))
            {
                lastTracked = index;
            }
        }

        var source = new JsonConfigurationSource
        {
            Path = LocalSettingsFileName,
            Optional = true,
            ReloadOnChange = !bool.TryParse(builder.Configuration["hostBuilder:reloadConfigOnChange"], out var reloads) || reloads,
            FileProvider = environment.ContentRootFileProvider,
        };

        // After the tracked files, not at the end, so that user secrets and environment variables still override it.
        if (lastTracked < 0)
        {
            sources.Add(source);
        }
        else
        {
            sources.Insert(lastTracked + 1, source);
        }

        return builder;
    }

    /// <summary>Binds a configuration section to settings, checks them, and registers them as a singleton.</summary>
    /// <typeparam name="TSettings">The settings type, whose property defaults apply to values the section omits.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <param name="section">The section to bind, such as <c>Market</c>.</param>
    /// <returns>The registered settings, for the composition root to read.</returns>
    /// <exception cref="InvalidOperationException">
    /// <typeparamref name="TSettings"/> is already registered; or the section contains a key no property reads, at any
    /// depth, a value fails a data annotation such as <c>[Range(1, 60)]</c>, or <see cref="ICheckedSettings.Check"/>
    /// records a problem. The message names each problem by its configuration key.
    /// </exception>
    [RequiresUnreferencedCode("Binds the settings from configuration by reflection, as ConfigurationBinder does.")]
    [RequiresDynamicCode("Binds the settings from configuration by reflection, as ConfigurationBinder does.")]
    public static TSettings AddSettings<TSettings>(this IHostApplicationBuilder builder, string section)
        where TSettings : class, new() =>
        builder.AddSettings<TSettings>(section, settings => settings);

    /// <summary>Binds a configuration section to settings, applies changes in code, checks the result, and registers it as a singleton.</summary>
    /// <typeparam name="TSettings">The settings type, whose property defaults apply to values the section omits.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <param name="section">The section to bind, such as <c>Market</c>.</param>
    /// <param name="configure">
    /// A function that returns the settings to use from those bound, such as
    /// <c>market =&gt; market with { ScanIntervalMinutes = 10 }</c>. Values it sets override configuration.
    /// </param>
    /// <returns>The registered settings, for the composition root to read.</returns>
    /// <exception cref="InvalidOperationException">
    /// <typeparamref name="TSettings"/> is already registered, or the settings are invalid, as for
    /// <see cref="AddSettings{TSettings}(IHostApplicationBuilder, string)"/>.
    /// </exception>
    [RequiresUnreferencedCode("Binds the settings from configuration by reflection, as ConfigurationBinder does.")]
    [RequiresDynamicCode("Binds the settings from configuration by reflection, as ConfigurationBinder does.")]
    public static TSettings AddSettings<TSettings>(this IHostApplicationBuilder builder, string section, Func<TSettings, TSettings> configure)
        where TSettings : class, new()
    {
        if (builder.Services.Any(descriptor => descriptor.ServiceType == typeof(TSettings)))
        {
            throw new InvalidOperationException($"{typeof(TSettings).Name} is already registered. Call AddSettings once for each settings type.");
        }

        var settings = SettingsReader.Read(builder.Configuration, section, configure);
        builder.Services.AddSingleton(settings);
        return settings;
    }
}

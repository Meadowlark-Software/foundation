using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.Hosting;

// Static because it only computes its result from its arguments.

/// <summary>
/// Provides binding of a configuration section to a settings type that holds only single values and lists of text, which
/// also works in an app published with trimming or native AOT.
/// </summary>
/// <remarks>
/// <see cref="SettingsReader"/> binds settings of any shape, but not in such an app. The configuration binder's source
/// generator does not set <c>init</c> properties and does not report that it left them out.
/// </remarks>
public static class PlainSettings
{
    /// <summary>What trimming must keep of a settings type.</summary>
    internal const DynamicallyAccessedMemberTypes Kept =
        DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor;

    /// <summary>Binds a configuration section to settings and checks them.</summary>
    /// <typeparam name="TSettings">The settings type, whose property defaults apply to values the section omits.</typeparam>
    /// <param name="configuration">The configuration to read.</param>
    /// <param name="section">The section to bind, such as <c>Market</c>.</param>
    /// <returns>The bound settings.</returns>
    /// <exception cref="InvalidOperationException">
    /// A value cannot be converted to its property's type; the section contains a key no property reads, or a single value for
    /// a list; or <see cref="ICheckedSettings.Check"/> records a problem. The message names each problem by its
    /// configuration key.
    /// </exception>
    /// <exception cref="NotSupportedException">
    /// A property of <typeparamref name="TSettings"/> is not plain, as for <see cref="Bind{TSettings}"/>.
    /// </exception>
    public static TSettings Read<[DynamicallyAccessedMembers(Kept)] TSettings>(IConfiguration configuration, string section)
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
    /// <param name="others">The keys of the section that something else reads, such as <c>OpenId</c>.</param>
    /// <returns>The settings <paramref name="configure"/> returned.</returns>
    /// <exception cref="InvalidOperationException">
    /// The settings are invalid, as for <see cref="Read{TSettings}(IConfiguration, string)"/>.
    /// </exception>
    /// <exception cref="NotSupportedException">
    /// A property of <typeparamref name="TSettings"/> is not plain, as for <see cref="Bind{TSettings}"/>.
    /// </exception>
    public static TSettings Read<[DynamicallyAccessedMembers(Kept)] TSettings>(
        IConfiguration configuration, string section, Func<TSettings, TSettings> configure, params string[] others)
        where TSettings : class, new()
    {
        var settings = configure(Bind<TSettings>(configuration, section));
        var check = new SettingsCheck(section).RejectUnknownKeys<TSettings>(configuration, others);
        (settings as ICheckedSettings)?.Check(check);
        SettingsCheck.ThrowIfAny(check);
        return settings;
    }

    /// <summary>Binds a configuration section to settings, without checking them.</summary>
    /// <typeparam name="TSettings">The settings type, whose property defaults apply to values the section omits.</typeparam>
    /// <param name="configuration">The configuration to read.</param>
    /// <param name="section">The section to bind, such as <c>Market</c>.</param>
    /// <returns>The bound settings.</returns>
    /// <exception cref="InvalidOperationException">A value cannot be converted to its property's type.</exception>
    /// <exception cref="NotSupportedException">
    /// A property of <typeparamref name="TSettings"/> is not a <see cref="string"/>, <see cref="bool"/>, <see cref="int"/>,
    /// <see cref="long"/>, <see cref="TimeSpan"/>, <see cref="Uri"/>, or <c>IReadOnlyList&lt;string&gt;</c>, or has a data
    /// annotation, which only <see cref="SettingsReader"/> checks.
    /// </exception>
    /// <remarks>
    /// Use <see cref="Read{TSettings}(IConfiguration, string)"/> instead, unless one error must report the problems of several
    /// sections. Then check each with <see cref="SettingsCheck.RejectUnknownKeys{TSettings}"/> and
    /// <see cref="ICheckedSettings.Check"/>.
    /// </remarks>
    public static TSettings Bind<[DynamicallyAccessedMembers(Kept)] TSettings>(IConfiguration configuration, string section)
        where TSettings : class, new()
    {
        var settings = new TSettings();
        foreach (var property in Properties<TSettings>())
        {
            var value = configuration.GetSection(section).GetSection(property.Name);
            if (property.PropertyType == typeof(IReadOnlyList<string>))
            {
                var items = value.GetChildren().Select(item => item.Value).OfType<string>().ToList();
                if (items.Count > 0)
                {
                    property.SetValue(settings, items);
                }
            }
            else if (value.Value is { } text)
            {
                property.SetValue(settings, Converted(property.PropertyType, text, value.Path));
            }
        }

        return settings;
    }

    /// <summary>Gets the properties of a settings type, and throws if one is not plain.</summary>
    internal static IReadOnlyList<PropertyInfo> Properties<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TSettings>()
    {
        var properties = typeof(TSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        foreach (var property in properties)
        {
            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            if (type != typeof(string) && type != typeof(bool) && type != typeof(int) && type != typeof(long) && type != typeof(TimeSpan)
                && type != typeof(Uri) && type != typeof(IReadOnlyList<string>))
            {
                throw new NotSupportedException(
                    $"{typeof(TSettings).Name}.{property.Name} is a {type.Name}, which plain settings cannot hold. Bind the settings with SettingsReader.");
            }

            if (property.IsDefined(typeof(ValidationAttribute), inherit: true))
            {
                throw new NotSupportedException(
                    $"{typeof(TSettings).Name}.{property.Name} has a data annotation, which plain settings do not check. Implement ICheckedSettings instead.");
            }
        }

        return properties;
    }

    private static object? Converted(Type type, string text, string path)
    {
        var plain = Nullable.GetUnderlyingType(type) ?? type;
        if (plain == typeof(string))
        {
            return text;
        }

        if (text.Length == 0 && (plain != type || plain == typeof(Uri)))
        {
            return null;
        }

        try
        {
            return plain == typeof(bool) ? bool.Parse(text)
                : plain == typeof(int) ? int.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture)
                : plain == typeof(long) ? long.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture)
                : plain == typeof(TimeSpan) ? TimeSpan.Parse(text, CultureInfo.InvariantCulture)
                : new Uri(text, UriKind.RelativeOrAbsolute);
        }
        catch (Exception exception) when (exception is FormatException or OverflowException)
        {
            // Leaves out the value, which may be a secret set under the wrong key.
            throw new InvalidOperationException($"The value of {path} is not a valid {plain.Name}.", exception);
        }
    }
}

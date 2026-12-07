using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.Web;

/// <summary>Checks that a section the package reads holds only the settings it reads.</summary>
/// <remarks>Static because it holds only the check.</remarks>
internal static class SettingsSection
{
    /// <summary>
    /// Throws when <paramref name="section"/> holds a key <typeparamref name="TSettings"/> has no property for, such as a
    /// misspelled limit or a service's own setting of the same section's name, which binding would ignore without a word.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="section">The section's name.</param>
    /// <param name="otherwise">What a service whose own settings are there does instead, if anything.</param>
    public static void ThrowIfUnknown<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TSettings>(
        IConfiguration configuration,
        string section,
        string otherwise = "")
    {
        var known = typeof(TSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(property => property.Name).ToArray();
        string[] unknown =
        [
            .. configuration.GetSection(section).GetChildren()
                .Select(child => $"{section}:{child.Key}")
                .Where(key => !known.Any(name => string.Equals(key, $"{section}:{name}", StringComparison.OrdinalIgnoreCase)))
                .Order(StringComparer.Ordinal),
        ];
        if (unknown.Length > 0)
        {
            throw new InvalidOperationException(
                $"{string.Join(", ", unknown)} {(unknown.Length == 1 ? "is not a setting" : "are not settings")} " +
                $"Meadowlark.Foundation.Web reads, so {(unknown.Length == 1 ? "it" : "they")} would change nothing; the {section} " +
                $"section takes {string.Join(", ", known)}.{otherwise}");
        }
    }
}

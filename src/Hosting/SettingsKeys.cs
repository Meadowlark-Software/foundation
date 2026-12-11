using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.Hosting;

/// <summary>
/// Finds the keys of a configuration section that no property of the settings it binds to reads, at every depth, which
/// binding would ignore without a word, such as a misspelled limit.
/// </summary>
/// <remarks>Static because it holds only the walk.</remarks>
internal static class SettingsKeys
{
    /// <summary>
    /// Each key under <paramref name="section"/> that none of <paramref name="types"/> has a property for, in order. With
    /// more than one type, a key counts as known when any of them reads it, and is followed into the types that do.
    /// </summary>
    [RequiresUnreferencedCode("Reads the public properties of the settings' type and of the types they hold.")]
    public static IReadOnlyList<string> Unknown(IConfigurationSection section, params IReadOnlyList<Type> types)
    {
        var unknown = new List<string>();
        Walk(section, types, unknown);
        return [.. unknown.Order(StringComparer.Ordinal)];
    }

    [RequiresUnreferencedCode("Reads the public properties of the settings' type and of the types they hold.")]
    private static void Walk(IConfigurationSection section, IReadOnlyList<Type> types, List<string> unknown)
    {
        if (types.Any(IsLeaf))
        {
            return;
        }

        Type[] items = [.. types.Select(ItemType).OfType<Type>()];
        if (items.Length > 0)
        {
            // A list's keys are its indexes and a dictionary's are the service's own, so only what each item holds is checked.
            foreach (var child in section.GetChildren())
            {
                Walk(child, items, unknown);
            }

            return;
        }

        var properties = types
            .SelectMany(type => type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            .Where(property => property.GetIndexParameters().Length == 0)
            .ToLookup(property => property.Name, property => property.PropertyType, StringComparer.OrdinalIgnoreCase);
        foreach (var child in section.GetChildren())
        {
            if (properties.Contains(child.Key))
            {
                Walk(child, [.. properties[child.Key]], unknown);
            }
            else
            {
                unknown.Add(child.Path);
            }
        }
    }

    /// <summary>A value that binds from one string, or from any keys of its own, so it has no keys to check.</summary>
    private static bool IsLeaf(Type type)
    {
        var plain = Nullable.GetUnderlyingType(type) ?? type;
        return plain.IsPrimitive || plain.IsEnum || plain == typeof(string) || plain == typeof(decimal) || plain == typeof(object)
            || plain == typeof(DateTime) || plain == typeof(DateTimeOffset) || plain == typeof(DateOnly) || plain == typeof(TimeOnly)
            || plain == typeof(TimeSpan) || plain == typeof(Guid) || plain == typeof(Uri) || plain == typeof(Version)
            || typeof(IConfiguration).IsAssignableFrom(plain);
    }

    /// <summary>What a list, array or dictionary holds; null for anything else.</summary>
    [RequiresUnreferencedCode("Reads the interfaces of the settings' type.")]
    private static Type? ItemType(Type type)
    {
        if (type.IsArray)
        {
            return type.GetElementType();
        }

        if (!typeof(IEnumerable).IsAssignableFrom(type))
        {
            return null;
        }

        var dictionary = Generic(type, typeof(IDictionary<,>)) ?? Generic(type, typeof(IReadOnlyDictionary<,>));
        return dictionary is not null ? dictionary.GenericTypeArguments[1] : Generic(type, typeof(IEnumerable<>))?.GenericTypeArguments[0];
    }

    [RequiresUnreferencedCode("Reads the interfaces of the settings' type.")]
    private static Type? Generic(Type type, Type definition) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == definition
            ? type
            : type.GetInterfaces().FirstOrDefault(face => face.IsGenericType && face.GetGenericTypeDefinition() == definition);
}

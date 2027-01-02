using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.Hosting;

// Static because it only computes its result from its arguments.

/// <summary>Provides a method that finds what binding a configuration section would silently ignore, at any depth.</summary>
internal static class SettingsKeys
{
    /// <summary>
    /// Gets a problem for each key under <paramref name="section"/> that none of <paramref name="types"/> has a property
    /// for, and for each list or dictionary that is a single value, in the order of their keys.
    /// </summary>
    /// <remarks>A key that any of the types reads is known, and its own keys are checked against the types of those properties.</remarks>
    [RequiresUnreferencedCode("Reads the public properties of the settings' type and of the types they hold.")]
    public static IReadOnlyList<string> Problems(IConfigurationSection section, params IReadOnlyList<Type> types)
    {
        var names = string.Join(" or ", types.Select(type => type.Name));
        var problems = new SortedDictionary<string, string>(StringComparer.Ordinal);
        Walk(section, types, names, problems);
        return [.. problems.Values];
    }

    /// <summary>Gets the problem with a key that no property reads.</summary>
    public static string Unread(IConfigurationSection key, string readers) => $"{key.Path} is not a setting {readers} reads";

    /// <summary>Gets the problem with a list that is a single value, or <see langword="null"/> if it is not one.</summary>
    /// <remarks>The message leaves out the value, which may be private. An empty value is an empty list, as JSON's <c>[]</c> is.</remarks>
    public static string? SingleValue(IConfigurationSection list) => SingleValue(list, "a list", "0");

    [RequiresUnreferencedCode("Reads the public properties of the settings' type and of the types they hold.")]
    private static void Walk(IConfigurationSection section, IReadOnlyList<Type> types, string readers, SortedDictionary<string, string> problems)
    {
        if (types.Any(IsLeaf))
        {
            return;
        }

        Type[] items = [.. types.Select(ItemType).OfType<Type>()];
        if (items.Length > 0)
        {
            if ((types.Any(IsDictionary) ? SingleValue(section, "named values", "name") : SingleValue(section)) is { } problem)
            {
                problems[section.Path] = problem;
            }

            // A list's keys are its indexes and a dictionary's are the service's own, so only the keys in each item are checked.
            foreach (var child in section.GetChildren())
            {
                Walk(child, items, readers, problems);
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
                Walk(child, [.. properties[child.Key]], readers, problems);
            }
            else
            {
                problems[child.Path] = Unread(child, readers);
            }
        }
    }

    private static string? SingleValue(IConfigurationSection section, string expected, string key) =>
        string.IsNullOrEmpty(section.Value) ? null : $"{section.Path} must be {expected}, such as {section.Path}:{key}; it is a single value";

    /// <summary>Determines whether a type binds from one string or from any keys, and so has no keys to check.</summary>
    private static bool IsLeaf(Type type)
    {
        var plain = Nullable.GetUnderlyingType(type) ?? type;
        return plain.IsPrimitive || plain.IsEnum || plain == typeof(string) || plain == typeof(decimal) || plain == typeof(object)
            || plain == typeof(DateTime) || plain == typeof(DateTimeOffset) || plain == typeof(DateOnly) || plain == typeof(TimeOnly)
            || plain == typeof(TimeSpan) || plain == typeof(Guid) || plain == typeof(Uri) || plain == typeof(Version)
            || plain == typeof(byte[])
            || typeof(IConfiguration).IsAssignableFrom(plain);
    }

    /// <summary>Gets the item type of a list, array, or dictionary, or <see langword="null"/> for any other type.</summary>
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

        return Dictionary(type) is { } dictionary ? dictionary.GenericTypeArguments[1] : Generic(type, typeof(IEnumerable<>))?.GenericTypeArguments[0];
    }

    [RequiresUnreferencedCode("Reads the interfaces of the settings' type.")]
    private static bool IsDictionary(Type type) => Dictionary(type) is not null;

    [RequiresUnreferencedCode("Reads the interfaces of the settings' type.")]
    private static Type? Dictionary(Type type) => Generic(type, typeof(IDictionary<,>)) ?? Generic(type, typeof(IReadOnlyDictionary<,>));

    [RequiresUnreferencedCode("Reads the interfaces of the settings' type.")]
    private static Type? Generic(Type type, Type definition) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == definition
            ? type
            : type.GetInterfaces().FirstOrDefault(face => face.IsGenericType && face.GetGenericTypeDefinition() == definition);
}

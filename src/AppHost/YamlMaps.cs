using YamlDotNet.RepresentationModel;

namespace Meadowlark.Foundation.AppHost;

// Static because extension methods must be.

/// <summary>Provides extension methods that read what a YAML file sets, where a map or a key may be missing.</summary>
internal static class YamlMaps
{
    public static YamlMappingNode? Map(this YamlMappingNode? parent, string key) =>
        parent is not null && parent.Children.TryGetValue(key, out var child) ? child as YamlMappingNode : null;

    public static string? Text(this YamlMappingNode? parent, string key) =>
        parent is not null && parent.Children.TryGetValue(key, out var child) ? (child as YamlScalarNode)?.Value : null;

    /// <summary>Gets the keys other than the expected ones, in alphabetical order.</summary>
    public static string[] KeysExcept(this YamlMappingNode? map, params string[] expected) =>
        map is null ? [] : [.. map.Children.Keys.Select(key => $"{key}").Except(expected, StringComparer.Ordinal).Order(StringComparer.Ordinal)];
}

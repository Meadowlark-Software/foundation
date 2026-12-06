using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;

namespace Meadowlark.Foundation.Hosting.Tests;

/// <summary>
/// Configuration over flat keys such as <c>Jobs:Off:0</c>, standing in for <c>ConfigurationBuilder</c>, which the
/// test project does not reference: keys ignore case and children come in key order, as there.
/// </summary>
internal sealed class DictionaryConfiguration : IConfigurationSection
{
    private readonly IReadOnlyDictionary<string, string?> _values;

    public DictionaryConfiguration(IReadOnlyDictionary<string, string?> values, string path = "")
    {
        _values = values;
        Path = path;
    }

    public string Key => Path[(Path.LastIndexOf(':', StringComparison.Ordinal) + 1)..];

    public string Path { get; }

    public string? Value
    {
        get => this[string.Empty];
        set => throw new NotSupportedException();
    }

    public string? this[string key]
    {
        get => _values.FirstOrDefault(entry => string.Equals(entry.Key, Combine(key), StringComparison.OrdinalIgnoreCase)).Value;
        set => throw new NotSupportedException();
    }

    public IConfigurationSection GetSection(string key) => new DictionaryConfiguration(_values, Combine(key));

    public IEnumerable<IConfigurationSection> GetChildren()
    {
        var prefix = Path.Length == 0 ? string.Empty : Path + ":";
        return _values.Keys
            .Where(key => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && key.Length > prefix.Length)
            .Select(key => key[prefix.Length..].Split(':')[0])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .Select(GetSection)
            .ToList();
    }

    public IChangeToken GetReloadToken() => new CancellationChangeToken(CancellationToken.None);

    private string Combine(string key) => (Path.Length, key.Length) switch
    {
        (0, _) => key,
        (_, 0) => Path,
        _ => Path + ":" + key,
    };
}

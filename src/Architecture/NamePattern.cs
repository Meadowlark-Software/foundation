using System.Text.RegularExpressions;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Represents a project name in the dependency table, which can contain <c>*</c> wildcards and the slice placeholder <c>X</c>.</summary>
/// <remarks>
/// <c>*</c> matches any characters, including dots. A dot-separated part that is exactly <c>X</c> matches one part, the
/// slice's name, and every <c>X</c> in a name matches the same part.
/// </remarks>
internal sealed class NamePattern
{
    private const string Slice = "X";
    private const string SliceGroup = "slice";

    private readonly Regex _regex;

    private NamePattern(string text)
    {
        Text = text;
        var parts = text.Split('.');
        HasSlice = parts.Contains(Slice, StringComparer.Ordinal);
        IsExact = !HasSlice && !text.Contains('*', StringComparison.Ordinal);

        var sliceSeen = false;
        var expressions = parts.Select(part =>
        {
            if (part != Slice)
            {
                return Regex.Escape(part).Replace(@"\*", ".*", StringComparison.Ordinal);
            }

            var expression = sliceSeen ? $@"\k<{SliceGroup}>" : $"(?<{SliceGroup}>[^.]+)";
            sliceSeen = true;
            return expression;
        });
        _regex = new Regex($@"^{string.Join(@"\.", expressions)}$", RegexOptions.CultureInvariant);
    }

    /// <summary>Gets the name as the table writes it.</summary>
    public string Text { get; }

    /// <summary>Gets a value indicating whether the name contains the slice placeholder.</summary>
    public bool HasSlice { get; }

    /// <summary>Gets a value indicating whether the name has no wildcard or placeholder.</summary>
    public bool IsExact { get; }

    /// <summary>Gets a value indicating whether the name is only the placeholder, which names a slice's contracts project.</summary>
    public bool IsSliceAlone => Text == Slice;

    public static NamePattern Parse(string text) => new(text);

    /// <summary>
    /// Matches a project name, returning the slice it binds, an empty string if the pattern has no placeholder, or
    /// <see langword="null"/> if it does not match.
    /// </summary>
    public string? Match(string name)
    {
        var match = _regex.Match(name);
        if (!match.Success)
        {
            return null;
        }

        return HasSlice ? match.Groups[SliceGroup].Value : string.Empty;
    }

    /// <summary>Returns the name with its placeholder replaced by <paramref name="slice"/>.</summary>
    public string Bind(string slice) =>
        HasSlice ? string.Join('.', Text.Split('.').Select(part => part == Slice ? slice : part)) : Text;
}

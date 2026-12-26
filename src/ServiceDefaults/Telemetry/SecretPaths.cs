using System.Text.RegularExpressions;

namespace Meadowlark.Foundation.ServiceDefaults.Telemetry;

/// <summary>Represents the paths whose remainder is a secret, and hides that remainder in text.</summary>
internal sealed record SecretPaths
{
    /// <summary>What replaces the part of a path that is secret.</summary>
    internal const string Hidden = "[secret]";

    private const string PathGroup = "path";

    private readonly Regex _pattern;

    private SecretPaths(Regex pattern) => _pattern = pattern;

    /// <summary>Creates the paths from their prefixes.</summary>
    /// <exception cref="ArgumentException">A prefix is not a path such as <c>/api/calendar</c>.</exception>
    public static SecretPaths Of(IReadOnlyList<string> prefixes)
    {
        foreach (var prefix in prefixes)
        {
            if (prefix.Length < 2 || prefix[0] != '/' || prefix[^1] == '/' || prefix.IndexOfAny(['{', '?', '#', ' ']) >= 0)
            {
                throw new ArgumentException(
                    $"The secret path is '{prefix}'; expected the part before the secret, such as '/api/calendar' for '/api/calendar/{{token}}'.",
                    nameof(prefixes));
            }
        }

        // Case is ignored because routing ignores it. The secret ends where a path in a sentence or an address would. A route's
        // template, such as '/api/calendar/{token}', holds no secret and names the request's span, so it is kept.
        return new SecretPaths(new Regex(
            $$"""(?<{{PathGroup}}>{{string.Join('|', prefixes.Select(Regex.Escape))}})/(?!\{)[^\s"'<>]+""",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture));
    }

    /// <summary>Hides the secret part of every such path in a text.</summary>
    public string Hide(string text) => _pattern.Replace(text, $"${{{PathGroup}}}/{Hidden}");

    /// <summary>Hides the secret part of every such path in a value that is text, a path, or an address. Returns any other value as it is.</summary>
    public object? HideIn(object? value)
    {
        var text = value switch
        {
            string already => already,
            Microsoft.AspNetCore.Http.PathString path => path.Value,
            Uri address => address.ToString(),
            _ => null,
        };
        return text is not null && _pattern.IsMatch(text) ? Hide(text) : value;
    }

    /// <summary>Hides the secret part of every such path in named values. Returns the same list if there is none.</summary>
    public IReadOnlyList<KeyValuePair<string, object?>> HideIn(IReadOnlyList<KeyValuePair<string, object?>> values)
    {
        KeyValuePair<string, object?>[]? hidden = null;
        for (var index = 0; index < values.Count; index++)
        {
            var value = values[index];
            var shown = HideIn(value.Value);
            if (!ReferenceEquals(shown, value.Value))
            {
                hidden ??= [.. values];
                hidden[index] = new KeyValuePair<string, object?>(value.Key, shown);
            }
        }

        return hidden ?? values;
    }
}

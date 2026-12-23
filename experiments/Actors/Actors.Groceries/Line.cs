using System.Text.RegularExpressions;

namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Something to buy, as in "2 lb ground beef".</summary>
/// <param name="Amount">How much, as it was written, or none if that was not said.</param>
internal sealed partial record Line(string Name, string? Amount)
{
    private const int LongestName = 80;

    /// <summary>Reads what a person typed.</summary>
    /// <remarks>Static: a pure function.</remarks>
    /// <returns>The line, or <see langword="null"/> if it names nothing, or is too long to be the name of a thing.</returns>
    public static Line? Parse(string text)
    {
        var match = Written().Match(text.Trim());
        var name = match.Groups["name"].Value.Trim();
        var amount = match.Groups["amount"].Value.Trim();
        return name.Length is 0 or > LongestName ? null : new Line(name, amount.Length == 0 ? null : amount);
    }

    /// <summary>Tells whether two names are of one thing, such as "Onion" and "onions".</summary>
    /// <remarks>Static: a pure function.</remarks>
    public static bool IsSame(string one, string other) => string.Equals(Stem(one), Stem(other), StringComparison.OrdinalIgnoreCase);

    // Enough for a shopping list: it need not be a word, only the same for both.
    private static string Stem(string name)
    {
        var trimmed = name.Trim();
        return trimmed.Length > 3 && trimmed.EndsWith('s') && !trimmed.EndsWith("ss", StringComparison.Ordinal) ? trimmed[..^1] : trimmed;
    }

    // A number, or a range or fraction, and then a unit if the next word is one. "7up" has no amount, as no space follows the number.
    [GeneratedRegex(
        """
        ^(?<amount>
            [\d½¼¾⅓⅔][\d\s½¼¾⅓⅔./,-]*
            (?:x(?=\s)|\s*(?:lbs?|oz|kg|g|ml|l|cups?|tbsp|tsp|cans?|bags?|box(?:es)?|bunch(?:es)?|packs?|jars?|bottles?|cloves?|heads?|loaf|loaves|dozen|gallons?)\b\.?)?
            (?=\s)
        )?
        \s*(?:of\s+)?(?<name>.*)$
        """,
        RegexOptions.IgnorePatternWhitespace | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex Written();
}

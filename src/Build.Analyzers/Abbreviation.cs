namespace Meadowlark.Foundation.Build.Analyzers;

/// <summary>Finds an abbreviation of two or more letters written in capitals inside a name.</summary>
internal static class Abbreviation
{
    /// <summary>
    /// Returns the first run of two or more capitals that is not the first letter of the next word, or <c>null</c>.
    /// In <c>IOException</c> it is <c>IO</c>; in <c>ADirectory</c>, <c>A</c> is a word of its own and nothing is found.
    /// </summary>
    public static string? FindIn(string name, int start)
    {
        var index = start;
        while (index < name.Length)
        {
            if (!char.IsUpper(name[index]))
            {
                index++;
                continue;
            }

            var runStart = index;
            while (index < name.Length && char.IsUpper(name[index]))
            {
                index++;
            }

            var length = index - runStart;
            if (index < name.Length && char.IsLower(name[index]))
            {
                length--;
            }

            if (length >= 2)
            {
                return name.Substring(runStart, length);
            }
        }

        return null;
    }

    /// <summary>Writes an abbreviation as a word: <c>IO</c> becomes <c>Io</c>.</summary>
    public static string AsWord(string abbreviation) =>
        abbreviation.Substring(0, 1) + abbreviation.Substring(1).ToLowerInvariant();
}

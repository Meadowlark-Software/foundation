namespace Meadowlark.Foundation.Build.Analyzers;

internal static class Abbreviation
{
    // A run's last capital starts the next word or code: IOException contains IO. ADirectory contains no abbreviation,
    // and neither does AP2Factory, whose P2 is a code.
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
            if (index < name.Length && (char.IsLower(name[index]) || char.IsDigit(name[index])))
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

    public static string AsWord(string abbreviation) =>
        abbreviation.Substring(0, 1) + abbreviation.Substring(1).ToLowerInvariant();
}

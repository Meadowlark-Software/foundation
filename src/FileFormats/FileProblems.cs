namespace Meadowlark.Foundation.FileFormats;

/// <summary>Represents the problems found in one file, so they can all be reported at once.</summary>
public sealed class FileProblems
{
    private readonly List<string> _found = [];

    internal FileProblems()
    {
    }

    /// <summary>Adds a problem.</summary>
    /// <param name="path">The location of the problem, such as <c>rates[3].currency</c>, or an empty string for the whole file.</param>
    /// <param name="problem">The rest of a sentence that starts with the path, such as <c>is not a currency</c>.</param>
    public void Add(string path, string problem) => _found.Add(path.Length == 0 ? problem : $"{path} {problem}");

    /// <summary>Adds a problem, as <see cref="Add"/> does, unless a condition is met.</summary>
    /// <param name="holds"><see langword="true"/> if the file follows the rule; otherwise, <see langword="false"/>.</param>
    /// <param name="path">The location the rule applies to.</param>
    /// <param name="problem">The rest of a sentence that starts with the path.</param>
    public void AddUnless(bool holds, string path, string problem)
    {
        if (!holds)
        {
            Add(path, problem);
        }
    }

    /// <summary>Adds a problem for each value that repeats an earlier one.</summary>
    /// <param name="values">The values, in file order.</param>
    /// <param name="path">The path of the list that contains them.</param>
    /// <param name="member">The member of each entry that must be unique.</param>
    /// <param name="comparer">The comparer for the values, or <see langword="null"/> to use ordinal comparison.</param>
    public void Distinct(IEnumerable<string> values, string path, string member, StringComparer? comparer = null)
    {
        var seen = new Dictionary<string, int>(comparer ?? StringComparer.Ordinal);

        foreach (var (index, value) in values.Index())
        {
            if (!seen.TryAdd(value, index))
            {
                Add(FormattableString.Invariant($"{path}[{index}].{member}"), FormattableString.Invariant($"repeats '{value}' from {path}[{seen[value]}]"));
            }
        }
    }

    /// <summary>Throws if any problem was added.</summary>
    /// <param name="source">The file's source, such as its path.</param>
    /// <param name="name">The name of the file format.</param>
    /// <exception cref="InvalidDataException">A problem was added; the message lists every problem.</exception>
    internal void ThrowIfAny(string source, string name)
    {
        if (_found.Count > 0)
        {
            throw new InvalidDataException($"'{source}' cannot be used as a {name}:{string.Concat(_found.Select(problem => $"{Environment.NewLine}  - {problem}"))}");
        }
    }
}

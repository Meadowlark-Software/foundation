namespace Meadowlark.Foundation.Platform.Configuration;

/// <summary>Everything wrong with one configuration file, so a person fixes it in one pass.</summary>
public sealed class ConfigProblems
{
    private readonly List<string> _found = [];

    internal ConfigProblems()
    {
    }

    /// <summary>Adds a problem.</summary>
    /// <param name="path">Where it is, such as <c>rates[3].currency</c>, or an empty string for the whole file.</param>
    /// <param name="problem">What is wrong, as the rest of a sentence the path begins, such as <c>is not a currency</c>.</param>
    public void Add(string path, string problem) => _found.Add(path.Length == 0 ? problem : $"{path} {problem}");

    /// <summary>Adds a problem, as <see cref="Add"/> does, unless a rule holds.</summary>
    /// <param name="holds">Whether the file keeps the rule.</param>
    /// <param name="path">Where the rule is about.</param>
    /// <param name="problem">What is wrong when it does not hold, as the rest of a sentence the path begins.</param>
    public void AddUnless(bool holds, string path, string problem)
    {
        if (!holds)
        {
            Add(path, problem);
        }
    }

    /// <summary>Adds a problem for each value that repeats an earlier one.</summary>
    /// <param name="values">The values, in file order.</param>
    /// <param name="path">The list they are in.</param>
    /// <param name="member">The member of each entry that must differ.</param>
    /// <param name="comparer">How two values compare, or <c>null</c> for exactly.</param>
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

    /// <summary>Refuses the file when anything is wrong with it.</summary>
    /// <param name="source">Which file it is.</param>
    /// <param name="name">What sort of file it is.</param>
    /// <exception cref="InvalidDataException">Something is wrong; the message lists all of it.</exception>
    internal void ThrowIfAny(string source, string name)
    {
        if (_found.Count > 0)
        {
            throw new InvalidDataException($"'{source}' cannot be used as a {name}:{string.Concat(_found.Select(problem => $"{Environment.NewLine}  - {problem}"))}");
        }
    }
}

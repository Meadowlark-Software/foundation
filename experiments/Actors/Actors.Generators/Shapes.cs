using System.Collections.Generic;
using System.Linq;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>The JSON shapes of a project's kinds and saved states, as lines of text that a review can read.</summary>
/// <remarks>
/// A line is a root (<c>kind accounts: Bank.AccountMessage</c>, <c>state Bank.Account: Bank.AccountState</c>), or a
/// member of a type a root leads to (<c>record Bank.AccountState balance: decimal</c>, <c>enum Bank.Currency Usd</c>), or sums up
/// how a projection works out its state (<c>projection Bank.Totals: 1f0c5a7e9b3d2468</c>).
/// </remarks>
internal sealed class Shapes
{
    public const string FileName = "ActorShapes.txt";
    public const string Kind = "kind";
    public const string Stream = "stream";
    public const string Key = "key";
    public const string Reply = "reply";
    public const string State = "state";
    public const string Projection = "projection";
    public const string Record = "record";
    public const string Union = "union";
    public const string Enum = "enum";

    private const string Optional = "optional ";
    private const string List = "list ";

    private readonly List<(int Line, string Name, string Shape)> _roots = [];
    private readonly List<(int Line, string Name, string Sum)> _projections = [];
    private readonly Dictionary<string, (string Sort, Dictionary<string, string> Members)> _types = new(StringComparer.Ordinal);

    public Shapes(IEnumerable<string> lines)
    {
        var index = 0;
        foreach (var line in lines)
        {
            Read(line, index++);
        }
    }

    public static string OptionalOf(string shape) => Optional + shape;

    public static string ListOf(string shape) => List + shape;

    /// <summary>Finds what was written in these shapes, and could not be read in those built now.</summary>
    public IEnumerable<ShapeProblem> ProblemsIn(Shapes now)
    {
        foreach (var (line, name, shape) in _roots)
        {
            var current = now._roots.Where(root => root.Name == name).Select(root => root.Shape).FirstOrDefault();
            if (current is not null)
            {
                var problems = new List<string>();
                Compare(now, (shape, current), name, problems, []);
                foreach (var problem in problems)
                {
                    yield return new ShapeProblem(line, $"{problem}, so what was written before could not be read; undo that, or delete this line if there is nothing to read");
                }
            }
            else if (name.StartsWith(Kind, StringComparison.Ordinal) || name.StartsWith(Stream, StringComparison.Ordinal) || name.StartsWith(State, StringComparison.Ordinal))
            {
                yield return new ShapeProblem(line, $"'{name}' is gone, and what it saved with it; undo that, rename it here if only its class was renamed, or delete this line");
            }
        }
    }

    /// <summary>Finds the projections that worked out their state otherwise when these shapes were written.</summary>
    /// <returns>Each one's name, and the index of the line that recorded it.</returns>
    public IEnumerable<(int Line, string Name)> ChangedProjectionsIn(Shapes now) => _projections
        .Where(old => now._projections.Any(each => each.Name == old.Name && each.Sum != old.Sum))
        .Select(old => (old.Line, old.Name));

    private void Read(string line, int index)
    {
        if (line.Length == 0 || line[0] == '#')
        {
            return;
        }

        var colon = line.IndexOf(": ", StringComparison.Ordinal);
        var name = colon < 0 ? line : line.Substring(0, colon);
        var shape = colon < 0 ? string.Empty : line.Substring(colon + 2);
        var words = name.Split(' ');
        if (words[0] is Kind or Stream or Key or State or Reply)
        {
            _roots.Add((index, name, shape));
        }
        else if (words[0] == Projection && words.Length > 1)
        {
            _projections.Add((index, words[1], shape));
        }
        else if (words.Length > 1)
        {
            if (!_types.TryGetValue(words[1], out var type))
            {
                type = (words[0], new Dictionary<string, string>(StringComparer.Ordinal));
                _types.Add(words[1], type);
            }

            if (words.Length > 2)
            {
                type.Members[words[2]] = shape;
            }
        }
    }

    private void Compare(Shapes now, (string Old, string New) shape, string where, List<string> problems, HashSet<(string Old, string New)> seen)
    {
        var (old, current) = shape;
        if (current.StartsWith(Optional, StringComparison.Ordinal))
        {
            // What was always there may become optional.
            Compare(now, (Without(old, Optional), Without(current, Optional)), where, problems, seen);
        }
        else if (old.StartsWith(Optional, StringComparison.Ordinal))
        {
            problems.Add($"'{where}' could be null, and now cannot");
        }
        else if (old.StartsWith(List, StringComparison.Ordinal) && current.StartsWith(List, StringComparison.Ordinal))
        {
            Compare(now, (Without(old, List), Without(current, List)), where, problems, seen);
        }
        else if (_types.TryGetValue(old, out var oldType) && now._types.TryGetValue(current, out var newType) && oldType.Sort == newType.Sort)
        {
            // A type may hold itself. Its own name is not in the JSON, so it may change.
            if (seen.Add(shape))
            {
                CompareMembers(now, oldType.Members, newType, where, problems, seen);
            }
        }
        else if ((old != current && (old, current) is not ("int32", "int64")) || _types.ContainsKey(old) != now._types.ContainsKey(current))
        {
            problems.Add($"'{where}' was {old}, and now is {current}");
        }
    }

    private void CompareMembers(
        Shapes now,
        Dictionary<string, string> old,
        (string Sort, Dictionary<string, string> Members) current,
        string where,
        List<string> problems,
        HashSet<(string Old, string New)> seen)
    {
        foreach (var member in old)
        {
            if (current.Members.TryGetValue(member.Key, out var shape))
            {
                Compare(now, (member.Value, shape), where + "." + member.Key, problems, seen);
            }
            else
            {
                problems.Add($"'{where}.{member.Key}' is gone");
            }
        }

        if (current.Sort == Record)
        {
            problems.AddRange(current.Members
                .Where(member => !old.ContainsKey(member.Key) && !member.Value.StartsWith(Optional, StringComparison.Ordinal))
                .Select(member => $"'{where}.{member.Key}' is new, and cannot be null"));
        }
    }

    private static string Without(string shape, string prefix) =>
        shape.StartsWith(prefix, StringComparison.Ordinal) ? shape.Substring(prefix.Length) : shape;
}

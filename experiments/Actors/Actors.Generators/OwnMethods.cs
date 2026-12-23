using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Which methods of one class do something, themselves or through others of its methods.</summary>
/// <typeparam name="T">What is known of the thing done.</typeparam>
/// <remarks>Filled by analyzer actions that run at the same time, and read once they are done.</remarks>
internal sealed class OwnMethods<T>
{
    private readonly ConcurrentBag<(ISymbol Method, T Done)> _direct = [];
    private readonly ConcurrentBag<(ISymbol Caller, ISymbol Called)> _calls = [];

    /// <summary>Gets those that do something, or call another.</summary>
    public IEnumerable<ISymbol> All => _direct.Select(each => each.Method).Concat(_calls.Select(each => each.Caller)).Distinct<ISymbol>(SymbolEqualityComparer.Default);

    public void Does(ISymbol method, T done) => _direct.Add((method.OriginalDefinition, done));

    public void Calls(ISymbol caller, ISymbol called) => _calls.Add((caller.OriginalDefinition, called.OriginalDefinition));

    /// <summary>Finds all that a method does, following the calls it makes.</summary>
    public IReadOnlyList<T> DoneBy(ISymbol method) => DoneIn(ReachedFrom([method]));

    /// <summary>Finds what some methods do themselves.</summary>
    public IReadOnlyList<T> DoneIn(HashSet<ISymbol> methods) => [.. _direct.Where(each => methods.Contains(each.Method)).Select(each => each.Done)];

    /// <summary>Finds some methods and all they call, directly or not.</summary>
    public HashSet<ISymbol> ReachedFrom(IEnumerable<ISymbol> methods)
    {
        var reached = new HashSet<ISymbol>(methods.Select(each => each.OriginalDefinition), SymbolEqualityComparer.Default);
        var next = new Queue<ISymbol>(reached);
        while (next.Count > 0)
        {
            var caller = next.Dequeue();
            foreach (var (_, called) in _calls.Where(call => SymbolEqualityComparer.Default.Equals(call.Caller, caller)))
            {
                if (reached.Add(called))
                {
                    next.Enqueue(called);
                }
            }
        }

        return reached;
    }
}

using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Meadowlark.Foundation.Actors;

/// <summary>Spreads each kind's actors over a fixed list of nodes by hashing each key with each node.</summary>
/// <remarks>
/// No node needs to ask another who owns an actor. Adding a node moves only the actors it takes, but the lists are
/// configuration: change them on every node together. An <see cref="ActorNode"/> that is given none finds the others by itself.
/// </remarks>
public sealed class RendezvousPlacement : IActorPlacement
{
    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _nodesByKind;

    /// <summary>Initializes a new instance of the <see cref="RendezvousPlacement"/> class.</summary>
    /// <param name="nodesByKind">The nodes that serve each kind.</param>
    public RendezvousPlacement(IReadOnlyDictionary<string, IReadOnlyList<string>> nodesByKind)
    {
        foreach (var (kind, nodes) in nodesByKind)
        {
            if (nodes.Count == 0)
            {
                throw new ArgumentException($"Expected at least one node for '{kind}', but there are none.", nameof(nodesByKind));
            }
        }

        _nodesByKind = nodesByKind;
    }

    /// <inheritdoc/>
    public string OwnerOf(string kind, string key)
    {
        if (!_nodesByKind.TryGetValue(kind, out var nodes))
        {
            throw new InvalidOperationException($"No node serves '{kind}'; the placement has [{string.Join(", ", _nodesByKind.Keys)}].");
        }

        return Choose(nodes, kind, key)!; // Not null, as the constructor saw that there are some.
    }

    /// <returns>The owner among some nodes, or <see langword="null"/> if there are none.</returns>
    internal static string? Choose(IEnumerable<string> nodes, string kind, string key) =>
        // The name breaks a tie, so the order the nodes are listed in never matters.
        nodes.OrderByDescending(node => Weight(node, kind, key)).ThenBy(node => node, StringComparer.Ordinal).FirstOrDefault();

    // Not string.GetHashCode, which differs between processes.
    private static ulong Weight(string node, string kind, string key) =>
        BinaryPrimitives.ReadUInt64LittleEndian(SHA256.HashData(Encoding.UTF8.GetBytes($"{node}/{kind}/{key}")));
}

namespace Meadowlark.Foundation.Actors;

/// <summary>Which processes are nodes, of which each says again every few seconds that it is.</summary>
/// <remarks>It sets its own time limits, and throws when it cannot tell whether it did what was asked.</remarks>
public interface INodeClaims
{
    /// <summary>Saves a claim, in place of any other of its name.</summary>
    /// <param name="claim">The claim, whose revision does not matter.</param>
    /// <returns>Its revision.</returns>
    ValueTask<ulong> ClaimAsync(NodeClaim claim);

    /// <summary>Saves a claim again, unless the one stored is another.</summary>
    /// <param name="claim">The claim, with the revision it was last saved as.</param>
    /// <returns>Its new revision, or <see langword="null"/> when the stored one is not that revision, or gone.</returns>
    ValueTask<ulong?> RenewAsync(NodeClaim claim);

    /// <summary>Removes a claim, unless it was saved again.</summary>
    /// <param name="claim">The claim, with the revision it was last known to be saved as.</param>
    /// <returns>Whether it is removed.</returns>
    ValueTask<bool> ReleaseAsync(NodeClaim claim);

    /// <summary>Lists the claims there are.</summary>
    /// <param name="cancellationToken">Stops the listing.</param>
    /// <returns>The claims, in any order.</returns>
    ValueTask<IReadOnlyList<NodeClaim>> ListAsync(CancellationToken cancellationToken);
}

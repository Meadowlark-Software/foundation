namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>Where the vault <c>WithKeyVaultDataProtection</c> is given departs from what it gets by default.</summary>
public sealed record KeyVaultDataProtectionOptions
{
    /// <summary>
    /// Whether the vault is published with purge protection, on by default: a deleted vault, and its keys, can then be
    /// recovered for its retention period, 90 days unless set otherwise, and no one can wipe them before. Losing the
    /// data protection key signs everyone out and leaves whatever the keys protected unreadable.
    /// </summary>
    /// <remarks>
    /// Once a vault has purge protection, Azure never turns it off, so turning this off later changes nothing on a vault
    /// already deployed. A deleted vault keeps its name for the retention period, so a deployment torn down and made
    /// again within it cannot reuse the vault's name. Turn it off only for a vault made and torn down often, such as one
    /// for tests, whose keys protect nothing that must last.
    /// </remarks>
    public bool PurgeProtection { get; init; } = true;
}

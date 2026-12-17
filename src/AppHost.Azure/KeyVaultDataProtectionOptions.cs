namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>Represents options for the vault that <c>WithKeyVaultDataProtection</c> uses.</summary>
public sealed record KeyVaultDataProtectionOptions
{
    /// <summary>
    /// Gets a value indicating whether the vault is published with purge protection. The default is <see langword="true"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// With purge protection, a deleted vault and its keys can be recovered for the retention period, 90 days by default,
    /// and no one can purge them before then. Losing the data protection key signs everyone out and leaves the protected
    /// data unreadable.
    /// </para>
    /// <para>
    /// Azure never turns purge protection off, so setting this to <see langword="false"/> later has no effect on a
    /// vault already deployed, and on a vault deployed without it, the next deployment turns it on for good. A deleted
    /// vault keeps its name for the retention period, so a deployment torn down and recreated within it cannot reuse
    /// the name: recover the deleted vault with <c>az keyvault recover</c>, or wait. Turn it off only for a vault that
    /// is created and torn down often, such as one for tests, whose keys protect nothing that must last.
    /// </para>
    /// </remarks>
    public bool PurgeProtection { get; init; } = true;
}

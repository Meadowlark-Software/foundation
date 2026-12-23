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
    /// Azure never turns purge protection off. Setting this property to <see langword="false"/> has no effect on a
    /// vault already deployed with purge protection, and a vault deployed without it gets it permanently at the next
    /// deployment that leaves this property <see langword="true"/>.
    /// </para>
    /// <para>
    /// A deleted vault keeps its name for the retention period, so a deployment that is deleted and recreated within
    /// that period cannot reuse the name: recover the deleted vault with <c>az keyvault recover</c>, or wait. Turn
    /// purge protection off only for a vault that is created and deleted often, such as one for tests, and whose keys
    /// protect nothing that must last.
    /// </para>
    /// </remarks>
    public bool PurgeProtection { get; init; } = true;
}

namespace Meadowlark.Foundation.DataProtection;

/// <summary>Defines the store of data protection keys that the processes sharing a key ring read.</summary>
/// <remarks>
/// <para>
/// The process that stores the keys, such as a migration job, calls <see cref="Fill"/> once the store is ready.
/// </para>
/// <para>
/// A revoked key no longer reads what it protected: cookies need only a new sign-in, but values stored for later, such
/// as tokens, become unreadable. Revoke keys from the process that stores them, then call <see cref="Fill"/>; until it
/// runs, no process can protect anything.
/// </para>
/// </remarks>
public interface IDataProtectionKeyStock
{
    /// <summary>
    /// Copies any keys not yet copied from the previous store, then stores enough new keys to reach a year ahead.
    /// </summary>
    /// <remarks>
    /// Calling it again while a year of keys is still ahead stores nothing. If every key is revoked or expired, the
    /// first key it stores is active immediately.
    /// </remarks>
    void Fill();
}

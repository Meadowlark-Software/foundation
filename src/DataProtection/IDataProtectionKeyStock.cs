namespace Meadowlark.Foundation.DataProtection;

/// <summary>Defines the store of data protection keys that the processes sharing a key ring read.</summary>
/// <remarks>
/// <para>
/// The process that stores the keys, such as a migration job, calls <see cref="Fill"/> once the store is ready.
/// </para>
/// <para>
/// Revoking a key makes the values it protected unreadable. Cookies need only a new sign-in, but stored values, such as
/// tokens, stay unreadable. Revoke keys from the process that stores them, and then call <see cref="Fill"/>. Until it
/// runs, no process can protect values.
/// </para>
/// </remarks>
public interface IDataProtectionKeyStock
{
    /// <summary>
    /// Copies any keys not yet copied from the previous store, then stores enough new keys to reach a year ahead.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The store holds unexpired keys that cannot be decrypted, and no active key that can be, such as after a move to
    /// another certificate. No new key is stored.
    /// </exception>
    /// <remarks>
    /// Calling it again while a year of keys is still ahead stores nothing. If every key is revoked or expired, the
    /// first key it stores is active immediately. It decrypts every unexpired key, and a key that it cannot decrypt does
    /// not count toward the year.
    /// </remarks>
    void Fill();
}

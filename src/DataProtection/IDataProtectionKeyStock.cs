namespace Meadowlark.Foundation.DataProtection;

/// <summary>Defines the store of data protection keys that the processes sharing a key ring read.</summary>
/// <remarks>The process that stores the keys, such as a migration job, calls <see cref="Fill"/> once the store is ready.</remarks>
public interface IDataProtectionKeyStock
{
    /// <summary>
    /// Copies any keys not yet copied from the previous store, then stores enough new keys to reach a year ahead.
    /// </summary>
    /// <remarks>Calling it again while a year of keys is still ahead stores nothing.</remarks>
    void Fill();
}

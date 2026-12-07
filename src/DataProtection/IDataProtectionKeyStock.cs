namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// Stores the keys the processes that share a key ring read: first any not yet copied from the store they were kept in
/// before, then enough new ones to reach a year ahead. The process that stores the keys, such as a migration job, runs it
/// once the store is ready.
/// </summary>
public interface IDataProtectionKeyStock
{
    /// <summary>Copies and stores the keys; running it again while a year is still ahead stores nothing.</summary>
    void Fill();
}

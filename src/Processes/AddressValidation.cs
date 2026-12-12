namespace Meadowlark.Foundation.Processes;

/// <summary>
/// Whether a 64-bit value could be a readable address in the target.
/// </summary>
/// <remarks>
/// A misread pointer reads successfully, so values that cannot be addresses are rejected before a byte is trusted. A
/// stale pointer into freed-but-mapped memory passes this check.
/// </remarks>
public static class AddressValidation
{
    /// <summary>
    /// The lowest address a 64-bit Windows process can map. Below it, a non-zero value is a
    /// misapplied offset rather than a pointer.
    /// </summary>
    /// <remarks>64 KiB, the size of the lowest reserved region.</remarks>
    public const long MinimumPlausibleAddress = 0x10000;

    /// <summary>
    /// The highest address this reader can reach: the top of user space on x64.
    /// </summary>
    /// <remarks>A value with bit 47 set is a sign-extended 32-bit number, not a user-mode pointer.</remarks>
    public const long MaximumUserAddress = 0x0000_7FFF_FFFF_FFFF;

    /// <summary>
    /// Whether the address is canonical for x64, which is the only form the processor will
    /// dereference.
    /// </summary>
    public static bool IsCanonical(long address) => address >> 47 is 0 or -1;

    /// <summary>
    /// Why the value cannot be a readable address, or <c>null</c> when it could be one.
    /// </summary>
    public static string? Describe(long address)
    {
        if (address == 0)
        {
            return "it is null";
        }

        if (address > 0 && address < MinimumPlausibleAddress)
        {
            return FormattableString.Invariant($"0x{address:X} is below the lowest mappable address (0x{MinimumPlausibleAddress:X}), which is what a pointer looks like when an offset was applied twice");
        }

        if (!IsCanonical(address))
        {
            return FormattableString.Invariant($"0x{address:X} is not canonical for x64: bits 63..48 must all repeat bit 47, and a value in between is a truncated or widened pointer rather than one the processor will dereference");
        }

        if ((ulong)address > (ulong)MaximumUserAddress)
        {
            return FormattableString.Invariant($"0x{address:X} is above the user-mode limit (0x{MaximumUserAddress:X}), which a user-mode read cannot reach — a pointer that high is a sign-extended or misread value rather than an address");
        }

        return null;
    }
}

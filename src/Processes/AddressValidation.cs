namespace Meadowlark.Foundation.Processes;

/// <summary>Provides checks of whether a 64-bit value could be a readable address in an x64 process.</summary>
/// <remarks>
/// A misread pointer still reads successfully, so reject values that cannot be addresses before trusting what they point
/// to. A stale pointer into freed but still mapped memory passes these checks.
/// </remarks>
public static class AddressValidation
{
    /// <summary>Represents the lowest address a 64-bit Windows process can map, 64 KiB.</summary>
    /// <remarks>A nonzero value below it is a misapplied offset rather than a pointer.</remarks>
    public const long MinimumPlausibleAddress = 0x10000;

    /// <summary>Represents the highest user-mode address on x64.</summary>
    /// <remarks>A value with bit 47 set is a sign-extended number, not a user-mode pointer.</remarks>
    public const long MaximumUserAddress = 0x0000_7FFF_FFFF_FFFF;

    /// <summary>Determines whether an address is canonical for x64, the only form the processor dereferences.</summary>
    /// <param name="address">The address to check.</param>
    /// <returns><see langword="true"/> if bits 63 to 48 all equal bit 47; otherwise, <see langword="false"/>.</returns>
    public static bool IsCanonical(long address) => address >> 47 is 0 or -1;

    /// <summary>Describes why a value cannot be a readable address.</summary>
    /// <param name="address">The value to check.</param>
    /// <returns>The reason the value cannot be a readable address, or <see langword="null"/> if it could be one.</returns>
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

        if ((ulong)address > MaximumUserAddress)
        {
            return FormattableString.Invariant($"0x{address:X} is above the user-mode limit (0x{MaximumUserAddress:X}), which a user-mode read cannot reach — a pointer that high is a sign-extended or misread value rather than an address");
        }

        return null;
    }
}

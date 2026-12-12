namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>
/// The pointer check a reader applies before it trusts an address. A stale or misread
/// pointer is the failure a memory read cannot report: it succeeds and returns whatever is there.
/// </summary>
public sealed class AddressValidationTests
{
    [Fact]
    public void ARealUserSpaceAddressIsAccepted()
    {
        Assert.Null(AddressValidation.Describe(0x0000_7FF6_1B40_0000));
        Assert.Null(AddressValidation.Describe(AddressValidation.MinimumPlausibleAddress));
        Assert.Null(AddressValidation.Describe(AddressValidation.MaximumUserAddress));
    }

    [Fact]
    public void ARejectionSaysWhatWasWrongWithTheValue()
    {
        // The message is the whole point of returning a reason rather than a boolean: "the path pointer
        // was 0x10" points at the offset that was applied twice, and "the pointer was invalid" does not.
        Assert.Contains("null", AddressValidation.Describe(0)!, StringComparison.OrdinalIgnoreCase);

        var small = AddressValidation.Describe(0x10)!;
        Assert.Contains("0x10", small, StringComparison.Ordinal);
        Assert.Contains("lowest mappable", small, StringComparison.Ordinal);

        var nonCanonical = AddressValidation.Describe(0x0000_8000_0000_0000)!;
        Assert.Contains("canonical", nonCanonical, StringComparison.Ordinal);
    }

    [Fact]
    public void AKernelAddressIsRejectedBecauseAUserModeReadCannotReachIt()
    {
        // A misread pointer is classically a sign-extended 32-bit value, which is canonical, so a canonicity check alone
        // would let the read fail with an opaque ERROR_PARTIAL_COPY.
        var reason = AddressValidation.Describe(unchecked((long)0xFFFF_8000_0000_0000))!;

        Assert.Contains("user-mode", reason, StringComparison.Ordinal);
        Assert.True(AddressValidation.IsCanonical(unchecked((long)0xFFFF_8000_0000_0000)));
    }

    [Fact]
    public void CanonicityIsTheBoundaryTheProcessorUses()
    {
        // Bit 47 is the sign bit of a canonical address: below it the high half must be clear, above it
        // must be set, and the first value on either side of the hole is where the processor faults.
        Assert.True(AddressValidation.IsCanonical(0x0000_7FFF_FFFF_FFFF));
        Assert.False(AddressValidation.IsCanonical(0x0000_8000_0000_0000));
        Assert.False(AddressValidation.IsCanonical(unchecked((long)0xFFFF_7FFF_FFFF_FFFF)));
        Assert.True(AddressValidation.IsCanonical(unchecked((long)0xFFFF_8000_0000_0000)));
    }
}

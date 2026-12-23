namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>Tests the check a reader makes before it uses an address.</summary>
/// <remarks>A read through a stale or misread pointer can succeed, so the read itself cannot report the error.</remarks>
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
        // A misread pointer is often a sign-extended 32-bit value, which is canonical. With only a canonicity check, the
        // read would fail with an unhelpful ERROR_PARTIAL_COPY.
        var reason = AddressValidation.Describe(unchecked((long)0xFFFF_8000_0000_0000))!;

        Assert.Contains("user-mode", reason, StringComparison.Ordinal);
        Assert.True(AddressValidation.IsCanonical(unchecked((long)0xFFFF_8000_0000_0000)));
    }

    [Fact]
    public void CanonicityIsTheBoundaryTheProcessorUses()
    {
        // These are the last canonical and the first noncanonical address at each end of the noncanonical range.
        Assert.True(AddressValidation.IsCanonical(0x0000_7FFF_FFFF_FFFF));
        Assert.False(AddressValidation.IsCanonical(0x0000_8000_0000_0000));
        Assert.False(AddressValidation.IsCanonical(unchecked((long)0xFFFF_7FFF_FFFF_FFFF)));
        Assert.True(AddressValidation.IsCanonical(unchecked((long)0xFFFF_8000_0000_0000)));
    }
}

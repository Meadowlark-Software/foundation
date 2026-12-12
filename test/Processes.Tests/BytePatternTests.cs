namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>
/// The byte-pattern matcher a module image is scanned with, tested as arithmetic over a
/// buffer: a scanner that matched the wrong byte would resolve a plausible wrong address.
/// </summary>
public sealed class BytePatternTests
{
    [Fact]
    public void AParsedPatternMatchesExactlyItsBytes()
    {
        var pattern = BytePattern.Parse("11 22 33 44 55 66 77");

        Assert.Equal(7, pattern.Length);
        Assert.True(pattern.Matches([0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77]));
        Assert.False(pattern.Matches([0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x78]));
        Assert.False(pattern.Matches([0x11, 0x22, 0x33]));
    }

    [Fact]
    public void AWildcardMatchesAnyByteAndOnlyWhereItSits()
    {
        var pattern = BytePattern.Parse("48 8B 05 ?? ?? ?? ??");

        Assert.True(pattern.Matches([0x48, 0x8B, 0x05, 0x00, 0x11, 0x22, 0x33]));
        Assert.True(pattern.Matches([0x48, 0x8B, 0x05, 0xFF, 0xFF, 0xFF, 0xFF]));
        Assert.False(pattern.Matches([0x48, 0x8B, 0x06, 0x00, 0x11, 0x22, 0x33]));
    }

    [Fact]
    public void FindFirstFindsTheOffsetOfAMatchBeyondTheFirstByte()
    {
        // The buffer deliberately starts with a byte the pattern also contains, so an implementation
        // that returned the first anchor hit rather than the first full match would return 0 here.
        var pattern = BytePattern.Parse("48 8B 8C C6");

        var buffer = new byte[] { 0x48, 0x00, 0x48, 0x03, 0x48, 0x8B, 0x8C, 0xC6, 0x00 };

        Assert.Equal(4, pattern.FindFirst(buffer));
        Assert.Equal(-1, pattern.FindFirst(new byte[] { 0x48, 0x8B, 0x8C }));
    }

    [Fact]
    public void FindFirstHandlesAMatchAtTheVeryEndAndTheVeryStart()
    {
        var pattern = BytePattern.Parse("AA BB");

        Assert.Equal(0, pattern.FindFirst([0xAA, 0xBB]));
        Assert.Equal(1, pattern.FindFirst([0x00, 0xAA, 0xBB]));
        Assert.Equal(-1, BytePattern.Parse("AA BB CC").FindFirst([0x00, 0xAA, 0xBB]));
    }

    [Fact]
    public void APatternThatIsAllWildcardsMatchesAtTheStart()
    {
        // Degenerate but real: a scanner given "?? ??" must match rather than loop forever or report
        // nothing, because "not found" is read as "this build changed".
        var pattern = BytePattern.Parse("?? ??");

        Assert.Equal(0, pattern.FindFirst([0x01, 0x02, 0x03]));
        Assert.Equal(-1, pattern.FindFirst([0x01]));
    }

    [Fact]
    public void MatchesAtRefusesAMatchThatWouldRunPastTheBuffer()
    {
        // Silently returning false would read as "the build changed", which is the one conclusion a
        // scanner must not reach by accident.
        var pattern = BytePattern.Parse("AA BB CC");

        Assert.Throws<ArgumentOutOfRangeException>(() => pattern.MatchesAt([0x00, 0xAA, 0xBB], 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => pattern.MatchesAt([0x00, 0xAA], -1));
    }

    [Fact]
    public void APatternRoundTripsThroughItsOwnText()
    {
        // A caller prints and saves the pattern it scanned with, so the text form has to be the canonical one.
        Assert.Equal("48 03 ?? C6", BytePattern.Parse("48 03 ?? C6").ToString());
        Assert.Equal("48 03 ?? C6", BytePattern.Parse("48  03\t??\nC6").ToString());
    }

    [Theory]
    [InlineData("4", "4")]
    [InlineData("48 0G", "0G")]
    [InlineData("48 030", "030")]
    [InlineData("0x48", "0x48")]
    public void APatternTokenThatIsNotTwoHexDigitsIsRejectedNamingTheToken(string pattern, string token)
    {
        var exception = Assert.Throws<FormatException>(() => BytePattern.Parse(pattern));

        Assert.Contains(token, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEmptyPatternIsRejected()
    {
        Assert.Throws<ArgumentException>(() => BytePattern.Parse("   "));
    }
}

using System.Globalization;

namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>Tests the byte-pattern matcher over buffers.</summary>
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
        // The buffer starts with the pattern's first byte, so returning the first anchor hit instead of the first full
        // match would return 0.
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
        // Reporting no match would suggest that the build changed.
        var pattern = BytePattern.Parse("?? ??");

        Assert.Equal(0, pattern.FindFirst([0x01, 0x02, 0x03]));
        Assert.Equal(-1, pattern.FindFirst([0x01]));
    }

    [Fact]
    public void FindFirstFindsTheSameOffsetAsTestingEachInTurn()
    {
        const int Seed = 31;

        // Few distinct bytes, zeros among them, so that runs repeat, overlap, and nearly match.
        var random = new Random(Seed);
        var found = 0;

        for (var round = 0; round < 5_000; round++)
        {
            var buffer = new byte[random.Next(0, 80)];
            var tokens = new string[random.Next(1, 8)];

            for (var index = 0; index < buffer.Length; index++)
            {
                buffer[index] = (byte)random.Next(3);
            }

            for (var index = 0; index < tokens.Length; index++)
            {
                tokens[index] = random.Next(4) == 0 ? "??" : random.Next(3).ToString("X2", CultureInfo.InvariantCulture);
            }

            var pattern = BytePattern.Parse(string.Join(' ', tokens));
            var expected = -1;

            for (var offset = 0; expected < 0 && offset + pattern.Length <= buffer.Length; offset++)
            {
                expected = pattern.MatchesAt(buffer, offset) ? offset : -1;
            }

            Assert.Equal(expected, pattern.FindFirst(buffer));
            found += expected < 0 ? 0 : 1;
        }

        Assert.InRange(found, 1_000, 4_000);
    }

    [Fact]
    public void MatchesAtRefusesAMatchThatWouldRunPastTheBuffer()
    {
        // Returning false would suggest that the build changed.
        var pattern = BytePattern.Parse("AA BB CC");

        Assert.Throws<ArgumentOutOfRangeException>(() => pattern.MatchesAt([0x00, 0xAA, 0xBB], 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => pattern.MatchesAt([0x00, 0xAA], -1));
    }

    [Fact]
    public void APatternRoundTripsThroughItsOwnText()
    {
        // A caller can save the text and parse it again.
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

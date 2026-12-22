using NSubstitute;

namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>
/// Tests that the module scanner finds a pattern after an unreadable page and across two regions, and that it tells a miss
/// from an incomplete scan.
/// </summary>
/// <remarks>The numbers are offsets from the image base, which <see cref="Image"/> converts to addresses.</remarks>
public sealed class ModuleScannerTests
{
    // Not `const`, because the compiler rejects a cast to `nint` that overflows on a 32-bit target.
    private static readonly long Base = 0x00007FF79A2B0000;
    private const string ModuleName = "target.exe";

    /// <summary>The bytes searched for.</summary>
    private static readonly byte[] Needle = [0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77];

    /// <summary>Represents one region of the image, at an offset from the image base.</summary>
    private sealed record Piece(long Offset, long Length, bool Readable);

    [Fact]
    public void APatternBehindAnUnreadablePageIsFoundBecauseTheWalkIsOverRegionsAndNotOverMegabytes()
    {
        // 0x1000..0x5C000 cannot be read and the needle is at +0x70458, inside the first megabyte.
        var pieces = new[]
        {
            new Piece(0x000000, 0x001000, Readable: true),
            new Piece(0x001000, 0x05B000, Readable: false),
            new Piece(0x05C000, 0x0A4000, Readable: true),
        };

        var reader = Image(0x200000, pieces, needleOffset: 0x070458);

        // The unreadable region makes a read of the whole first megabyte fail.
        Assert.Throws<MemoryReadException>(() => reader.ReadBytes((nint)Base, 1 << 20));

        var result = new ModuleScanner(reader).Find(Pattern());

        Assert.Equal((nint)(Base + 0x070458), result.Match);
        Assert.True(result.IsConclusive);
        Assert.Equal(0x0A5000L, result.BytesReadable);
        Assert.DoesNotContain("inconclusive", result.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void APatternAcrossTheSeamBetweenTwoReadableRegionsIsFound()
    {
        // The kernel starts a new region wherever protection changes, so a needle can cross two readable regions.
        var pieces = new[]
        {
            new Piece(0x000000, 0x001000, Readable: true),
            new Piece(0x001000, 0x001000, Readable: true),
        };

        var reader = Image(0x2000, pieces, needleOffset: 0x000FFC);

        var result = new ModuleScanner(reader).Find(Pattern());

        Assert.Equal((nint)(Base + 0x000FFC), result.Match);
        Assert.True(result.IsConclusive);
    }

    [Fact]
    public void AMissWithEveryReadableByteSearchedIsConclusive()
    {
        var pieces = new[] { new Piece(0x000000, 0x004000, Readable: true) };

        var reader = Image(0x4000, pieces);

        var result = new ModuleScanner(reader).Find(Pattern());

        Assert.Null(result.Match);
        Assert.True(result.IsConclusive);
        Assert.Equal(0x4000L, result.BytesReadable);
        Assert.Equal(0x4000L, result.BytesSearched);
        Assert.Equal(0L, result.BytesUnsearched);
        Assert.Contains("not found", result.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void AMissWithAReadableSpanLostIsNotConclusiveAndSaysItWasNotLookedAt()
    {
        // The kernel reports the region as readable, but a read of one page fails, and the pattern could be in that page.
        var pieces = new[] { new Piece(0x000000, 0x200000, Readable: true) };

        var reader = Image(0x200000, pieces, holes: [0x180000]);

        var result = new ModuleScanner(reader).Find(Pattern());

        Assert.Null(result.Match);
        Assert.False(result.IsConclusive);
        Assert.Equal(0x200000L, result.BytesReadable);
        Assert.Equal(0L, result.BytesSearched);
        Assert.Equal(0x200000L, result.BytesUnsearched);
        Assert.Equal(1, result.SpansUnreadable);
        Assert.Contains("inconclusive", result.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void BytesOutsideTheModuleAreNotSearchedEvenWhenTheRegionHoldingThemIsReadable()
    {
        // The region starts before the image base and ends after the image, so its outer bytes are not the module's.
        var pieces = new[] { new Piece(-0x1000, 0x3000, Readable: true) };

        var reader = Image(0x1000, pieces);

        var result = new ModuleScanner(reader).Find(Pattern());

        Assert.Equal(0x1000L, result.BytesReadable);
        Assert.Equal(0x1000L, result.BytesSearched);
    }

    /// <summary>Gets the needle as a pattern.</summary>
    private static BytePattern Pattern() => BytePattern.Parse("11 22 33 44 55 66 77");

    /// <summary>Creates a reader over an image made of the given regions.</summary>
    /// <param name="size">The size of the image.</param>
    /// <param name="pieces">The regions of the image, readable or not.</param>
    /// <param name="needleOffset">The offset of the needle in the image, or <see langword="null"/> for an image without it.</param>
    /// <param name="holes">The offsets in readable regions where a read fails.</param>
    private static IMemoryReader Image(
        long size,
        Piece[] pieces,
        long? needleOffset = null,
        long[]? holes = null)
    {
        var reader = Substitute.For<IMemoryReader>();

        reader.Module.Returns(new ModuleImage(ModuleName, (nint)Base, size));

        reader.Query(Arg.Any<nint>()).Returns(call =>
        {
            var piece = At(pieces, call.Arg<nint>() - Base);

            return piece is null
                ? throw new MemoryReadException(
                    FormattableString.Invariant($"Nothing is mapped at 0x{(long)call.Arg<nint>():X}."),
                    call.Arg<nint>(),
                    0,
                    0)
                : new MemoryRegion(
                    BaseAddress: (nint)(Base + piece.Offset),
                    Size: (nuint)piece.Length,
                    IsReadable: piece.Readable,
                    Origin: MemoryOrigin.Image);
        });

        reader.ReadBytes(Arg.Any<nint>(), Arg.Any<int>()).Returns(call =>
        {
            var offset = call.Arg<nint>() - Base;
            var count = call.Arg<int>();

            // A read can cross adjacent readable regions, but every byte must be readable.
            var covered = 0L;
            var cursor = offset;

            while (covered < count)
            {
                var piece = At(pieces, cursor);

                if (piece is null || !piece.Readable)
                {
                    throw new MemoryReadException(
                        FormattableString.Invariant($"0x{(long)call.Arg<nint>():X} cannot be read for {count} byte(s)."),
                        call.Arg<nint>(),
                        count,
                        0);
                }

                var reach = Math.Min(piece.Offset + piece.Length, offset + count);
                covered += reach - cursor;
                cursor = reach;
            }

            if (holes is not null && Array.Exists(holes, hole => hole >= offset && hole < offset + count))
            {
                throw new MemoryReadException(
                    FormattableString.Invariant($"0x{(long)call.Arg<nint>():X} was not read."), call.Arg<nint>(), count, 0);
            }

            var window = new byte[count];

            if (needleOffset is { } at)
            {
                // The window can hold only part of the needle.
                var from = Math.Max(offset, at);
                var to = Math.Min(offset + count, at + Needle.Length);

                if (to > from)
                {
                    Buffer.BlockCopy(Needle, (int)(from - at), window, (int)(from - offset), (int)(to - from));
                }
            }

            return window;
        });

        return reader;
    }

    private static Piece? At(Piece[] pieces, long offset)
    {
        foreach (var piece in pieces)
        {
            if (offset >= piece.Offset && offset < piece.Offset + piece.Length)
            {
                return piece;
            }
        }

        return null;
    }
}

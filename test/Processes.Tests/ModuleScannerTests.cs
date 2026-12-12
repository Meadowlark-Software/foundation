using NSubstitute;

namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>
/// The module scanner's coverage: a pattern after an unreadable page, a pattern across a region seam, and the
/// difference between a miss and a place the scan never looked.
/// </summary>
/// <remarks>
/// A signature can sit in the first megabyte of an image behind a <c>PAGE_NOACCESS</c> gap. A scan that loses that
/// chunk and reports "not found" looks exactly like an update having moved the code. Fixture numbers are offsets from the image base, and
/// <see cref="Image"/> turns them into absolute addresses.
/// </remarks>
public sealed class ModuleScannerTests
{
    // Not `const`: a constant of that size cast to `nint` is a compile-time overflow on a 32-bit target.
    private static readonly long Base = 0x00007FF79A2B0000;
    private const string ModuleName = "target.exe";

    /// <summary>The bytes searched for.</summary>
    private static readonly byte[] Needle = [0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77];

    /// <summary>One piece of the image's mapped span, as an offset from the image base.</summary>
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

        // The unreadable run makes the whole first megabyte unreadable as one range, so a chunked scan of the
        // span sees none of it.
        Assert.Throws<MemoryReadException>(() => reader.ReadBytes((nint)Base, 1 << 20));

        var result = new ModuleScanner(reader).Find(Pattern());

        Assert.Equal((nint)(Base + 0x070458), result.Match);
        Assert.True(result.IsConclusive);
        Assert.Equal(0x0A5000L, result.BytesReadable);
        Assert.DoesNotContain("NOT LOOKED AT", result.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void APatternAcrossTheSeamBetweenTwoReadableRegionsIsFound()
    {
        // The kernel splits a readable run wherever the protection word changes, so a needle across the
        // boundary is whole in neither region; merging them into one span is what keeps it findable.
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
        // A span the kernel called readable that then could not be read: the pattern can be in exactly the
        // page that failed, so the result is not usable as evidence about the build.
        var pieces = new[] { new Piece(0x000000, 0x200000, Readable: true) };

        var reader = Image(0x200000, pieces, holes: [0x180000]);

        var result = new ModuleScanner(reader).Find(Pattern());

        Assert.Null(result.Match);
        Assert.False(result.IsConclusive);
        Assert.Equal(0x200000L, result.BytesReadable);
        Assert.Equal(0L, result.BytesSearched);
        Assert.Equal(0x200000L, result.BytesUnsearched);
        Assert.Equal(1, result.SpansUnreadable);
        Assert.Contains("NOT LOOKED AT", result.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void BytesOutsideTheModuleAreNotSearchedEvenWhenTheRegionHoldingThemIsReadable()
    {
        // A region can start before the image base; searching it would report another module's bytes as this
        // one's, and the rva computed from such a match would be nonsense.
        var pieces = new[] { new Piece(-0x1000, 0x3000, Readable: true) };

        var reader = Image(0x1000, pieces);

        var result = new ModuleScanner(reader).Find(Pattern());

        Assert.Equal(0x1000L, result.BytesReadable);
        Assert.Equal(0x1000L, result.BytesSearched);
    }

    /// <summary>The needle as a pattern.</summary>
    private static BytePattern Pattern() => BytePattern.Parse("11 22 33 44 55 66 77");

    /// <summary>A reader over an image whose mapped span is these pieces, with the needle at an offset if there is one.</summary>
    /// <param name="size">How long the module's mapped span is.</param>
    /// <param name="pieces">The regions the span is broken into, readable or not, as image offsets.</param>
    /// <param name="needleOffset">Where the needle's first byte sits, or <c>null</c> for an image without it.</param>
    /// <param name="holes">Offsets the kernel calls readable and a read still fails at.</param>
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
            var piece = At(pieces, (long)call.Arg<nint>() - Base);

            return piece is null
                ? throw new MemoryReadException(
                    FormattableString.Invariant($"nothing is mapped at 0x{(long)call.Arg<nint>():X}"),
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
            var offset = (long)call.Arg<nint>() - Base;
            var count = call.Arg<int>();

            // Every byte of the range has to be readable, so the walk crosses a seam between adjacent readable
            // regions rather than stopping at it.
            var covered = 0L;
            var cursor = offset;

            while (covered < count)
            {
                var piece = At(pieces, cursor);

                if (piece is null || !piece.Readable)
                {
                    throw new MemoryReadException(
                        FormattableString.Invariant($"0x{(long)call.Arg<nint>():X} cannot be read for {count} byte(s)"),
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
                    FormattableString.Invariant($"0x{(long)call.Arg<nint>():X} was not read"), call.Arg<nint>(), count, 0);
            }

            var window = new byte[count];

            if (needleOffset is { } at)
            {
                // The needle is laid where it really is, so a match is a property of the address.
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

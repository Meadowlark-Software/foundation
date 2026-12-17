namespace Meadowlark.Foundation.Processes;

/// <summary>Represents the result of a scan of a module's image for a byte pattern.</summary>
/// <param name="Pattern">The pattern scanned for.</param>
/// <param name="Match">The address of the first match, or <see langword="null"/> if none was found.</param>
/// <param name="BytesSearched">The number of the image's readable bytes that were read and searched.</param>
/// <param name="BytesReadable">The number of bytes in the image's readable regions.</param>
/// <param name="SpansRead">The number of readable spans read completely.</param>
/// <param name="SpansUnreadable">The number of readable spans with a chunk that could not be read, which are not counted as searched.</param>
/// <remarks>
/// A scan that skipped part of the image and found nothing is not evidence that the build changed; check
/// <see cref="IsConclusive"/>.
/// </remarks>
public sealed record ModuleScanResult(
    BytePattern Pattern,
    nint? Match,
    long BytesSearched,
    long BytesReadable,
    int SpansRead,
    int SpansUnreadable)
{
    /// <summary>
    /// Gets a value indicating whether the result is conclusive: a match always is, and a miss is only if every readable
    /// byte of the image was searched.
    /// </summary>
    public bool IsConclusive => Match is not null || BytesSearched >= BytesReadable;

    /// <summary>Gets the number of the image's readable bytes that were not searched.</summary>
    public long BytesUnsearched => BytesReadable - BytesSearched;

    /// <inheritdoc/>
    public override string ToString()
    {
        if (Match is { } match)
        {
            return FormattableString.Invariant(
                $"{Pattern}: found at 0x{(long)match:X}, {BytesSearched} of {BytesReadable} readable byte(s) searched");
        }

        if (IsConclusive)
        {
            return FormattableString.Invariant(
                $"{Pattern}: not found, and all {BytesReadable} readable byte(s) were searched in {SpansRead} span(s)");
        }

        return FormattableString.Invariant(
            $"{Pattern}: NOT LOOKED AT — {BytesSearched} of {BytesReadable} readable byte(s) searched in {SpansRead} span(s), {SpansUnreadable} span(s) lost to unreadable pages");
    }
}

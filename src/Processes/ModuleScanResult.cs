namespace Meadowlark.Foundation.Processes;

/// <summary>What one scan of the module image found, how much of the image it saw, and what it cost.</summary>
/// <param name="Pattern">The pattern that was scanned for.</param>
/// <param name="Match">The absolute address of the first match, or <c>null</c>.</param>
/// <param name="BytesSearched">How many of the image's readable bytes were read and searched.</param>
/// <param name="BytesReadable">How many bytes the image's readable regions hold.</param>
/// <param name="SpansRead">How many readable spans were read whole.</param>
/// <param name="SpansUnreadable">How many readable spans lost a chunk and were not credited.</param>
/// <remarks>
/// A scan that skipped most of the image and found nothing is not evidence that the build changed;
/// <see cref="IsConclusive"/> states that distinction.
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
    /// Whether the result decides the question: a match always does, and a miss does only when every
    /// readable byte of the image was searched.
    /// </summary>
    /// <remarks>An unread page is exactly where a pattern can hide.</remarks>
    public bool IsConclusive => Match is not null || BytesSearched >= BytesReadable;

    /// <summary>How many of the image's readable bytes were never examined.</summary>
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

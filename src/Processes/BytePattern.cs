using System.Globalization;
using System.Text;

namespace Meadowlark.Foundation.Processes;

/// <summary>Represents a byte pattern with wildcards to scan a module image for.</summary>
/// <remarks>
/// Use a pattern instead of a literal address. An update to the module usually changes addresses, but not the instructions
/// that use them.
/// </remarks>
public sealed record BytePattern
{
    private readonly byte[] _bytes;
    private readonly bool[] _known;
    private readonly int _runStart;
    private readonly int _runLength;

    private BytePattern(byte[] bytes, bool[] known)
    {
        _bytes = bytes;
        _known = known;
        Length = bytes.Length;

        (_runStart, _runLength) = SelectiveRun(bytes, known);
    }

    /// <summary>Gets the number of bytes the pattern spans.</summary>
    public int Length { get; }

    /// <summary>Parses a whitespace-separated pattern such as <c>48 03 C7 ?? 49 8B 8C C6</c>.</summary>
    /// <param name="text">The pattern, in which each token is two hexadecimal digits or a wildcard (<c>?</c> or <c>??</c>).</param>
    /// <returns>The parsed pattern.</returns>
    /// <exception cref="ArgumentException"><paramref name="text"/> is <see langword="null"/>, empty, or whitespace.</exception>
    /// <exception cref="FormatException">A token is neither two hexadecimal digits nor a wildcard.</exception>
    public static BytePattern Parse(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        var tokens = text.Split(
            [' ', '\t', '\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (tokens.Length == 0)
        {
            throw new FormatException($"The pattern '{text}' holds no bytes.");
        }

        var bytes = new byte[tokens.Length];
        var known = new bool[tokens.Length];

        for (var index = 0; index < tokens.Length; index++)
        {
            var token = tokens[index];

            if (token is "?" or "??")
            {
                known[index] = false;
                continue;
            }

            if (token.Length != 2 ||
                !byte.TryParse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out bytes[index]))
            {
                throw new FormatException(
                    $"'{token}' in the pattern '{text}' is not two hexadecimal digits or a wildcard ('?' or '??').");
            }

            known[index] = true;
        }

        return new BytePattern(bytes, known);
    }

    /// <summary>Determines whether the pattern matches a buffer at an offset.</summary>
    /// <param name="memory">The buffer to test.</param>
    /// <param name="offset">The offset in <paramref name="memory"/> where the match must start.</param>
    /// <returns><see langword="true"/> if the pattern matches at <paramref name="offset"/>; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="offset"/> is negative, or the pattern would run past the end of <paramref name="memory"/>.
    /// </exception>
    public bool MatchesAt(ReadOnlySpan<byte> memory, int offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);

        if (offset + Length > memory.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(offset),
                offset,
                $"A {Length}-byte pattern at offset {offset} runs past the {memory.Length}-byte buffer.");
        }

        for (var index = 0; index < Length; index++)
        {
            if (_known[index] && memory[offset + index] != _bytes[index])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Determines whether a buffer matches the pattern exactly.</summary>
    /// <param name="memory">The buffer to test.</param>
    /// <returns>
    /// <see langword="true"/> if <paramref name="memory"/> is as long as the pattern and matches it; otherwise,
    /// <see langword="false"/>.
    /// </returns>
    public bool Matches(ReadOnlySpan<byte> memory) =>
        memory.Length == Length && MatchesAt(memory, 0);

    /// <summary>Finds the first match of the pattern in a buffer.</summary>
    /// <param name="memory">The buffer to search.</param>
    /// <returns>The offset of the first match, or -1 if there is none.</returns>
    public int FindFirst(ReadOnlySpan<byte> memory)
    {
        if (memory.Length < Length)
        {
            return -1;
        }

        if (_runLength == 0)
        {
            // Every byte is a wildcard, so the pattern matches at offset 0.
            return 0;
        }

        // IndexOf is vectorized, so it finds the run much faster than a loop can test each offset.
        var run = _bytes.AsSpan(_runStart, _runLength);
        var starts = memory.Slice(_runStart, memory.Length - Length + _runLength);
        var offset = 0;

        while (starts[offset..].IndexOf(run) is var skipped && skipped >= 0)
        {
            offset += skipped;

            // Where the run repeats, testing the next offset is faster than starting IndexOf again.
            do
            {
                if (MatchesAt(memory, offset))
                {
                    return offset;
                }

                offset++;
            }
            while (offset + Length <= memory.Length && starts[offset] == run[0]);
        }

        return -1;
    }

    /// <summary>Gets the run of known bytes that is likely to occur least often in an image.</summary>
    /// <returns>The run's start and length, or a length of 0 if every byte is a wildcard.</returns>
    /// <remarks>
    /// That is the run with the most nonzero bytes, and the longest of those. Zeros fill much of an image, so a run of only
    /// zeros would stop the search at nearly every offset there.
    /// </remarks>
    private static (int Start, int Length) SelectiveRun(byte[] bytes, bool[] known)
    {
        var best = (Start: 0, Length: 0);
        var bestNonzero = 0;
        var start = 0;

        while (start < bytes.Length)
        {
            if (!known[start])
            {
                start++;
                continue;
            }

            var end = start;
            var nonzero = 0;

            while (end < bytes.Length && known[end])
            {
                nonzero += bytes[end] == 0 ? 0 : 1;
                end++;
            }

            if (nonzero > bestNonzero || (nonzero == bestNonzero && end - start > best.Length))
            {
                best = (start, end - start);
                bestNonzero = nonzero;
            }

            start = end;
        }

        return best;
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var text = new StringBuilder(Length * 3);

        for (var index = 0; index < Length; index++)
        {
            if (index > 0)
            {
                text.Append(' ');
            }

            text.Append(_known[index] ? _bytes[index].ToString("X2", CultureInfo.InvariantCulture) : "??");
        }

        return text.ToString();
    }
}

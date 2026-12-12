using System.Globalization;
using System.Text;

namespace Meadowlark.Foundation.Processes;

/// <summary>
/// A byte pattern with wildcards, to scan a module image for.
/// </summary>
/// <remarks>
/// A literal address goes stale silently after an update, while the instruction that uses it keeps its shape.
/// </remarks>
public sealed record BytePattern
{
    private readonly byte[] _bytes;
    private readonly bool[] _known;
    private readonly int _anchor;
    private readonly byte _anchorByte;

    private BytePattern(byte[] bytes, bool[] known)
    {
        _bytes = bytes;
        _known = known;
        Length = bytes.Length;

        var anchor = Array.IndexOf(known, true);
        _anchor = anchor;
        _anchorByte = anchor < 0 ? (byte)0 : bytes[anchor];
    }

    /// <summary>How many bytes the pattern spans.</summary>
    public int Length { get; }

    /// <summary>
    /// Parses a space-separated pattern such as <c>48 03 C7 ?? 49 8B 8C C6</c>.
    /// </summary>
    /// <param name="text">The pattern; each token is two hex digits or a wildcard (<c>?</c> or <c>??</c>).</param>
    /// <exception cref="FormatException">A token is neither, naming it and the pattern.</exception>
    /// <remarks>Strict: a typo'd token would make the scan report "not found" as if the build had changed.</remarks>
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
                    $"'{token}' in the pattern '{text}' is not a wildcard or two hexadecimal digits, so the " +
                    "pattern would either match nothing or match something the build does not contain.");
            }

            known[index] = true;
        }

        return new BytePattern(bytes, known);
    }

    /// <summary>Whether the pattern matches starting exactly at <paramref name="offset"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The match would run past the buffer.</exception>
    public bool MatchesAt(ReadOnlySpan<byte> memory, int offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);

        if (offset + Length > memory.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(offset),
                offset,
                $"A {Length}-byte pattern at {offset} runs past the {memory.Length}-byte buffer.");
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

    /// <summary>Whether the buffer is exactly this pattern.</summary>
    public bool Matches(ReadOnlySpan<byte> memory) =>
        memory.Length == Length && MatchesAt(memory, 0);

    /// <summary>The offset of the first match in the buffer, or <c>-1</c> when there is none.</summary>
    /// <remarks>Anchored on the first constrained byte, so a mismatch costs one comparison.</remarks>
    public int FindFirst(ReadOnlySpan<byte> memory)
    {
        if (memory.Length < Length)
        {
            return -1;
        }

        var last = memory.Length - Length;

        if (_anchor < 0)
        {
            // Every byte is a wildcard, so the pattern matches at the first position (or nowhere).
            return 0;
        }

        for (var offset = 0; offset <= last; offset++)
        {
            if (memory[offset + _anchor] == _anchorByte && MatchesAt(memory, offset))
            {
                return offset;
            }
        }

        return -1;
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

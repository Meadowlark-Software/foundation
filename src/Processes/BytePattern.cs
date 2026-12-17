using System.Globalization;
using System.Text;

namespace Meadowlark.Foundation.Processes;

/// <summary>Represents a byte pattern with wildcards to scan a module image for.</summary>
/// <remarks>
/// Use a pattern instead of a literal address: an address goes stale silently after an update, while the instruction that
/// uses it keeps its shape.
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

    /// <summary>Gets the number of bytes the pattern spans.</summary>
    public int Length { get; }

    /// <summary>Parses a whitespace-separated pattern such as <c>48 03 C7 ?? 49 8B 8C C6</c>.</summary>
    /// <param name="text">The pattern, in which each token is two hexadecimal digits or a wildcard (<c>?</c> or <c>??</c>).</param>
    /// <returns>The parsed pattern.</returns>
    /// <exception cref="ArgumentException"><paramref name="text"/> is <see langword="null"/>, empty, or whitespace.</exception>
    /// <exception cref="FormatException">A token is neither two hexadecimal digits nor a wildcard.</exception>
    /// <remarks>Parsing is strict because a mistyped token would make a scan report "not found" as if the build had changed.</remarks>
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

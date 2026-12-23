using System.Globalization;
using System.Text;

namespace Meadowlark.Foundation.Actors.Nats;

/// <summary>Provides how a name of any characters is written where NATS allows few, such as in a subject.</summary>
/// <remarks>Static: pure functions of the name.</remarks>
internal static class NatsNames
{
    /// <summary>Writes any byte but a letter, a digit, <c>-</c> and <c>_</c> as <c>=</c> and its hexadecimal, so that names stay distinct.</summary>
    public static string Escape(string name)
    {
        var escaped = new StringBuilder();
        foreach (var each in Encoding.UTF8.GetBytes(name))
        {
            if (char.IsAsciiLetterOrDigit((char)each) || each is (byte)'-' or (byte)'_')
            {
                escaped.Append((char)each);
            }
            else
            {
                escaped.Append(CultureInfo.InvariantCulture, $"={each:X2}");
            }
        }

        return escaped.ToString();
    }

    public static string Unescape(string escaped)
    {
        var bytes = new List<byte>();
        for (var index = 0; index < escaped.Length; index++)
        {
            if (escaped[index] == '=')
            {
                bytes.Add(byte.Parse(escaped.AsSpan(index + 1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                index += 2;
            }
            else
            {
                bytes.Add((byte)escaped[index]);
            }
        }

        return Encoding.UTF8.GetString([.. bytes]);
    }
}

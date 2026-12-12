using Meadowlark.Foundation.Processes.Input;
using Meadowlark.Foundation.Processes.Windows.Input;
namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>The one table from an <see cref="InputKey"/> to a Windows virtual-key code.</summary>
/// <remarks>
/// The iteration over every member is in <see cref="PostMessageTransportTests"/>; this holds that each letter decodes
/// to its own code rather than merely to some code.
/// </remarks>
public sealed class WindowsInputKeyMapTests
{
    [Theory]
    [InlineData(InputKey.I, 0x49)]
    [InlineData(InputKey.Q, 0x51)]
    [InlineData(InputKey.C, 0x43)]
    [InlineData(InputKey.T, 0x54)]
    public void ALettersCodeIsItsAsciiValue(InputKey key, int code) => Assert.Equal(code, WindowsInputKeyMap.Decode(key));

    [Fact]
    public void AnUnknownKeyIsRefusedByNameRatherThanDecodingToTheDefault()
    {
        // The table is a lookup rather than a switch with a default, so a member this build never mapped throws on the
        // first press and names itself instead of pressing code zero.
        var exception = Assert.Throws<ArgumentException>(() => WindowsInputKeyMap.Decode((InputKey)int.MaxValue));

        Assert.Contains("Unknown key", exception.Message, StringComparison.Ordinal);
    }
}

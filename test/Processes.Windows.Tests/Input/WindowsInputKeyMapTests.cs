using Meadowlark.Foundation.Processes.Input;
using Meadowlark.Foundation.Processes.Windows.Input;
namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Tests the map from an <see cref="InputKey"/> to a Windows virtual-key code.</summary>
/// <remarks>
/// <see cref="PostMessageTransportTests"/> checks that every key has a code; these tests check that a letter has its own.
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
        var exception = Assert.Throws<ArgumentException>(() => WindowsInputKeyMap.Decode((InputKey)int.MaxValue));

        Assert.Contains("has no virtual-key code", exception.Message, StringComparison.Ordinal);
    }
}

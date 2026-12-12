using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>Every transport has one word, and anything else is refused.</summary>
public sealed class InputTransportSpellingTests
{
    [Theory]
    [InlineData("patched", InputTransport.Patched)]
    [InlineData("  INJECTED ", InputTransport.Injected)]
    [InlineData("Posted", InputTransport.Posted)]
    public void AWordDenotesItsTransport(string text, InputTransport expected)
    {
        Assert.True(InputTransportSpelling.TryParse(text, out var transport));
        Assert.Equal(expected, transport);
    }

    [Theory]
    [InlineData("")]
    [InlineData("sendinput")]
    [InlineData("patched,injected")]
    public void AnythingElseIsRefused(string text)
    {
        Assert.False(InputTransportSpelling.TryParse(text, out _));
    }
}

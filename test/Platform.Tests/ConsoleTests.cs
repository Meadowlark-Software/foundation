using Meadowlark.Foundation.Platform.Testing;

namespace Meadowlark.Foundation.Platform.Tests;

public sealed class ConsoleTests
{
    [Fact]
    public void TheInMemoryConsoleReadsItsInputAndKeepsEachStreamApart()
    {
        using var console = new InMemoryConsole("first\nsecond\n");

        var line = console.In.ReadLine();
        console.Out.WriteLine("usage: tool <path>");
        console.Error.Write("no path given");

        Assert.Equal("first", line);
        Assert.Equal("usage: tool <path>" + Environment.NewLine, console.Written);
        Assert.Equal("no path given", console.ErrorWritten);
    }

    [Fact]
    public void TheProcessConsoleHandsOutTheProcessStreams()
    {
        var console = new ProcessConsole();

        Assert.NotNull(console.Out);
        Assert.NotNull(console.Error);
        Assert.NotNull(console.In);
    }

    [Fact]
    public void AnInMemoryConsoleIsATerminalUnlessToldItIsRedirected()
    {
        using var terminal = new InMemoryConsole();
        using var piped = new InMemoryConsole { IsOutputRedirected = true, IsErrorRedirected = true, IsInputRedirected = true };

        Assert.False(terminal.IsOutputRedirected || terminal.IsErrorRedirected || terminal.IsInputRedirected);
        Assert.True(piped.IsOutputRedirected && piped.IsErrorRedirected && piped.IsInputRedirected);
    }
}

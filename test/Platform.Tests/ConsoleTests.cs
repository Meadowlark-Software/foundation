using System.Text;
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
    public void TheInMemoryConsolesTranscriptKeepsOutputAndErrorsInTheOrderTheyWereWritten()
    {
        using var console = new InMemoryConsole();

        console.Out.WriteLine("copying a.txt");
        console.Error.WriteLine("a.txt is missing");
        console.Out.WriteLine("copying b.txt");

        Assert.Equal(
            string.Join(Environment.NewLine, "copying a.txt", "a.txt is missing", "copying b.txt", string.Empty),
            console.Transcript);
    }

    [Fact]
    public async Task EveryWayOfWritingReachesTheStreamAndTheTranscriptOnce()
    {
        using var console = new InMemoryConsole();
        var cancellationToken = TestContext.Current.CancellationToken;

        foreach (var writer in new[] { console.Out, console.Error })
        {
            writer.Write('a');
            writer.Write("b");
            writer.Write("c".ToCharArray());
            writer.Write("d".AsSpan());
            writer.Write(new StringBuilder("e"));
            writer.Write(6);
            writer.Write("{0}", "g");
            writer.WriteLine("h".AsSpan());
            writer.WriteLine(new StringBuilder("i"));
            await writer.WriteAsync('j');
            await writer.WriteAsync("k", cancellationToken);
            await writer.WriteAsync("l".AsMemory(), cancellationToken);
            await writer.WriteAsync(new StringBuilder("m"), cancellationToken);
            await writer.WriteLineAsync("n", cancellationToken);
            await writer.WriteLineAsync("o".AsMemory(), cancellationToken);
            await writer.WriteLineAsync(new StringBuilder("p"), cancellationToken);
            await writer.WriteLineAsync(cancellationToken);
        }

        var once = string.Join(Environment.NewLine, "abcde6gh", "i", "jklmn", "o", "p", string.Empty, string.Empty);
        Assert.Equal(once, console.Written);
        Assert.Equal(once, console.ErrorWritten);
        Assert.Equal(once + once, console.Transcript);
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

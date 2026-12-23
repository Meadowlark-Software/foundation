using NATS.Client.Core;

namespace Meadowlark.Foundation.Actors.Nats.Tests;

public sealed class NatsActorsTests : IAsyncDisposable
{
    // Its own names per test, as tests share the server.
    private readonly string _application = $"t{Guid.NewGuid():N}";
    private readonly NatsConnection _nats;
    private readonly List<ActorNode> _nodes = [];

    public NatsActorsTests(NatsServer server)
    {
        _nats = new NatsConnection(new NatsOpts { Url = server.Url });
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes)
        {
            await node.DisposeAsync();
        }

        await _nats.DisposeAsync();
    }

    [Fact]
    public async Task AnActorIsReachedSavedPublishedAndFollowedByOtherNodesOfItsApplicationOnly()
    {
        var a = await StartAsync(_application, "a");
        var b = await StartAsync(_application, "b");
        var other = await StartAsync($"{_application}-other", "a");
        await using var pages = b.Get(MeterMessage.Kind, "m").FollowPages(Cancellation).GetAsyncEnumerator(Cancellation);
        Assert.Equal(0, await NextAsync(pages));

        var printer = a.Get(PrinterMessage.Kind, "m");
        (await printer.PrintAsync(3, Cancellation)).Require();

        Assert.Equal(3, await NextAsync(pages));
        Assert.Equal(3, (await b.Get(MeterMessage.Kind, "m").GetPagesAsync(Cancellation, after: printer)).Require());
        Assert.Equal(0, (await other.Get(PrinterMessage.Kind, "m").GetPrintedAsync(Cancellation)).Require());
        Assert.Equal(0, (await other.Get(MeterMessage.Kind, "m").GetPagesAsync(Cancellation)).Require());

        // It was saved, so the next process has it.
        await a.DisposeAsync();
        await b.DisposeAsync();
        var next = await StartAsync(_application, "c");
        Assert.Equal(3, (await next.Get(PrinterMessage.Kind, "m").GetPrintedAsync(Cancellation)).Require());
    }

    [Theory]
    [InlineData("")]
    [InlineData("my app")]
    [InlineData("a.b")]
    public async Task AnApplicationHasANameThatASubjectCanHold(string name)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => NatsActors.OpenAsync(_nats, name, Cancellation));
    }

    private static async Task<int> NextAsync(IAsyncEnumerator<int> answers)
    {
        Assert.True(await answers.MoveNextAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(30), Cancellation));
        return answers.Current;
    }

    private async Task<ActorNode> StartAsync(string application, string name)
    {
        var options = new ActorNodeOptions { Name = name, ActorFailed = (_, _) => { } };
        var node = new ActorNode(options, await NatsActors.OpenAsync(_nats, application, Cancellation), TimeProvider.System);
        _nodes.Add(node);
        node.Serve(PrinterMessage.Kind, _ => new Printer());
        node.Serve(MeterMessage.Kind, _ => new Meter());
        await node.StartAsync(Cancellation);
        return node;
    }
}

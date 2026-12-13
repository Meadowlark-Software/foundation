using System.CommandLine;
using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Platform.DependencyInjection;
using Meadowlark.Foundation.Platform.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Commands.Tests;

public sealed class CommandRunnerTests : IDisposable
{
    private readonly InMemoryConsole _console = new("typed input");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _console.Dispose();

    [Fact]
    public async Task ACommandRunsWithItsOwnServicesAndTheConsoleItWasGiven()
    {
        var command = new StubCommand("greet")
        {
            ExitCode = 7,
            OnExecute = context =>
            {
                Assert.Same(_console, context.Console);
                Assert.Same(_console, context.Services.GetRequiredService<IConsole>());
                context.Console.Out.Write(context.Services.GetRequiredService<StubCommand.Greeting>().Text);
            },
        };

        var exitCode = await CommandRunner.RunAsync(["greet"], [command], "A tool.", _console, Token);

        Assert.Equal(7, exitCode);
        Assert.Equal("hello from greet", _console.Written);
    }

    [Fact]
    public async Task ACommandThatRegistersThePlatformServicesStillGetsTheConsoleItWasGiven()
    {
        var command = new StubCommand("echo")
        {
            OnRegister = services => services.AddPlatformServices(),
            OnExecute = context =>
            {
                var console = context.Services.GetRequiredService<IConsole>();
                console.Out.Write(console.In.ReadToEnd());
            },
        };

        await CommandRunner.RunAsync(["echo"], [command], "A tool.", _console, Token);

        Assert.Equal("typed input", _console.Written);
    }

    [Fact]
    public async Task OnlyTheCommandThatRunsRegistersItsServices()
    {
        var named = new StubCommand("named");
        var other = new StubCommand("other");

        await CommandRunner.RunAsync(["named"], [named, other], "A tool.", _console, Token);

        Assert.True(named.Registered);
        Assert.False(other.Registered);
        Assert.False(other.Ran);
    }

    [Fact]
    public async Task ACommandReadsItsArgumentsAndOptions()
    {
        var path = Arguments.Create<string>("path", "The file.");
        var count = new Option<int>("--count");
        (string? Path, int Count) read = default;
        var command = new StubCommand("read")
        {
            Arguments = [path],
            Options = [count],
            OnExecute = context => read = (context.ParseResult.GetValue(path), context.ParseResult.GetValue(count)),
        };

        await CommandRunner.RunAsync(["read", "notes.txt", "--count", "3"], [command], "A tool.", _console, Token);

        Assert.Equal(("notes.txt", 3), read);
    }

    [Fact]
    public async Task ANestedCommandRunsAndItsGroupDoesNot()
    {
        var leaf = new StubCommand("leaf");
        var group = new StubCommand("group") { SubCommands = [leaf] };

        Assert.Equal(StandardExitCodes.Ok, await CommandRunner.RunAsync(["group", "leaf"], [group], "A tool.", _console, Token));

        Assert.True(leaf.Ran);
        Assert.False(group.Registered);
        Assert.False(group.Ran);
    }

    [Theory]
    [InlineData("group")]
    [InlineData("unknown")]
    [InlineData("group", "leaf", "--unknown")]
    public async Task ACommandLineThatNamesNoCommandIsBadUsage(params string[] args)
    {
        var leaf = new StubCommand("leaf");
        var group = new StubCommand("group") { SubCommands = [leaf] };

        Assert.Equal(StandardExitCodes.Usage, await CommandRunner.RunAsync(args, [group], "A tool.", _console, Token));

        Assert.False(leaf.Ran);
        Assert.False(group.Ran);
        Assert.NotEmpty(_console.ErrorWritten);
    }

    [Fact]
    public async Task HelpIsWrittenToTheOutputAndSucceeds()
    {
        var exitCode = await CommandRunner.RunAsync(["--help"], [new StubCommand("greet")], "A tool.", _console, Token);

        Assert.Equal(StandardExitCodes.Ok, exitCode);
        Assert.Contains("A tool.", _console.Written, StringComparison.Ordinal);
        Assert.Contains("The greet command.", _console.Written, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARootCommandRunsUnlessASubCommandIsNamed()
    {
        var sub = new StubCommand("sub") { ExitCode = 2 };
        var root = new StubCommand("root") { ExitCode = 3, SubCommands = [sub] };

        Assert.Equal(2, await CommandRunner.RunAsync(["sub"], root, _console, Token));
        Assert.False(root.Ran);

        Assert.Equal(3, await CommandRunner.RunAsync([], root, _console, Token));
        Assert.True(root.Ran);
    }

    [Fact]
    public async Task CancellingTheTokenCancelsTheCommand()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var canceled = false;
        StubCommand command = null!;
        command = new StubCommand("wait")
        {
            OnExecute = _ =>
            {
                source.Cancel();
                canceled = command.RanWith.IsCancellationRequested;
            },
        };

        await CommandRunner.RunAsync(["wait"], [command], "A tool.", _console, source.Token);

        Assert.True(canceled);
    }

    [Fact]
    public async Task ACommandThatDoesNotImplementExecuteSaysWhichOneItIs()
    {
        ICommandDefinition command = new EmptyCommand();
        using var provider = new ServiceCollection().BuildServiceProvider();
        var context = new CommandContext(provider, new RootCommand().Parse([]), _console);

        var exception = await Assert.ThrowsAsync<NotImplementedException>(() => command.Execute(context, Token));

        Assert.Contains("'empty'", exception.Message, StringComparison.Ordinal);
    }

    private sealed class EmptyCommand : ICommandDefinition
    {
        public string Name => "empty";

        public string Description => "Does nothing.";
    }
}

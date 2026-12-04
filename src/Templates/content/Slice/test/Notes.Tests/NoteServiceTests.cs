using Meadowlark.Starling.Notes.Services;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Meadowlark.Starling.Notes.Tests;

public sealed class NoteServiceTests
{
    private const string Ada = "ada";

    private static readonly DateTimeOffset Morning = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);

    private readonly INoteRepository _repository = Substitute.For<INoteRepository>();
    private readonly NoteService _service;

    public NoteServiceTests()
    {
        _service = new NoteService(_repository, new FakeTimeProvider(Morning));
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheNoteIsKeptWithoutItsSurroundingSpaceAtTheTimeItWasWritten()
    {
        var kept = new Note { Id = 1, Text = "Buy milk", WrittenAt = Morning };
        _repository.AddAsync(Ada, "Buy milk", Morning, Token).Returns(kept);

        var outcome = await _service.WriteAsync(Ada, new NewNote { Text = "  Buy milk \n" }, Token);

        Assert.Equal(new WriteNoteOutcome.Written(kept), outcome);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \t\n")]
    public async Task EachNoteThatSaysNothingIsRefusedAsRequired(string text)
    {
        var outcome = await _service.WriteAsync(Ada, new NewNote { Text = text }, Token);

        Assert.Equal(new WriteNoteOutcome.Refused("required"), outcome);
        await _repository.DidNotReceive().AddAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EachNoteLongerThanTheLimitIsRefusedAsTooLong()
    {
        var outcome = await _service.WriteAsync(Ada, new NewNote { Text = new string('a', NoteService.MaxLength + 1) }, Token);

        Assert.Equal(new WriteNoteOutcome.Refused("tooLong"), outcome);
    }

    [Fact]
    public async Task EachNoteOfExactlyTheLimitIsKept()
    {
        var text = new string('a', NoteService.MaxLength);
        _repository.AddAsync(Ada, text, Morning, Token).Returns(new Note { Id = 1, Text = text, WrittenAt = Morning });

        var outcome = await _service.WriteAsync(Ada, new NewNote { Text = text }, Token);

        Assert.IsType<WriteNoteOutcome.Written>(outcome);
    }
}

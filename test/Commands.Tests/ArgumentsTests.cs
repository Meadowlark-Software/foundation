using System.CommandLine;

namespace Meadowlark.Foundation.Commands.Tests;

public sealed class ArgumentsTests
{
    [Fact]
    public void ARequiredArgumentThatIsOmittedIsAParseError()
    {
        var argument = Arguments.Create<string>("path", "The file.");

        Assert.NotEmpty(Parse(argument).Errors);
        Assert.Equal("notes.txt", Parse(argument, "notes.txt").GetValue(argument));
    }

    [Fact]
    public void AnOptionalArgumentThatIsOmittedIsNull()
    {
        var argument = Arguments.Optional<string?>("path", "The file.");
        var omitted = Parse(argument);

        Assert.Empty(omitted.Errors);
        Assert.Null(omitted.GetValue(argument));
    }

    [Fact]
    public void AnArgumentWithADefaultTakesItWhenOmitted()
    {
        var argument = Arguments.Create("count", "How many.", 5);

        Assert.Equal(5, Parse(argument).GetValue(argument));
        Assert.Equal(8, Parse(argument, "8").GetValue(argument));
    }

    private static ParseResult Parse(Argument argument, params string[] args) => new RootCommand { argument }.Parse(args);
}

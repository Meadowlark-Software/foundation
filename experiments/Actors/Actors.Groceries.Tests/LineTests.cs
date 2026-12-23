namespace Meadowlark.Foundation.Actors.Groceries.Tests;

public sealed class LineTests
{
    [Theory]
    [InlineData("milk", "milk", null)]
    [InlineData("  ground beef ", "ground beef", null)]
    [InlineData("2 onions", "onions", "2")]
    [InlineData("2 lb ground beef", "ground beef", "2 lb")]
    [InlineData("1 1/2 cups rice", "rice", "1 1/2 cups")]
    [InlineData("½ cup of cream", "cream", "½ cup")]
    [InlineData("500g flour", "flour", "500g")]
    [InlineData("2x tortillas", "tortillas", "2x")]
    [InlineData("2-3 limes", "limes", "2-3")]
    [InlineData("1 can black beans", "black beans", "1 can")]
    [InlineData("1 candle", "candle", "1")]
    [InlineData("2 large eggs", "large eggs", "2")]
    [InlineData("7up", "7up", null)]
    [InlineData("1 lb. shrimp", "shrimp", "1 lb.")]
    public void ALineIsReadAsAPersonWritesIt(string text, string name, string? amount) => Assert.Equal(new Line(name, amount), Line.Parse(text));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ALineThatNamesNothingIsNone(string text) => Assert.Null(Line.Parse(text));

    [Fact]
    public void ANameThatIsTooLongIsNone()
    {
        Assert.NotNull(Line.Parse(new string('a', 80)));
        Assert.Null(Line.Parse(new string('a', 81)));
    }

    [Theory]
    [InlineData("Onion", "onions", true)]
    [InlineData("milk", " Milk", true)]
    [InlineData("glass", "glas", false)]
    [InlineData("rice", "rice vinegar", false)]
    public void OneAndManyAreTheSameThing(string one, string other, bool isSame) => Assert.Equal(isSame, Line.IsSame(one, other));

    [Theory]
    [InlineData("Red onions", "Produce")]
    [InlineData("frozen peas", "Frozen")]
    [InlineData("chicken stock", "Pantry")]
    [InlineData("chicken thighs", "Meat")]
    [InlineData("eggs", "Dairy")]
    [InlineData("birthday candles", "Other")]
    public void ASectionIsGuessedFromTheName(string name, string section) => Assert.Equal(section, Sections.Guess(name).ToString());
}

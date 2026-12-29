using System.Text.Json;
using System.Text.Json.Serialization;

namespace Meadowlark.Foundation.FileFormats.Tests;

public sealed class FileFormatTests
{
    private static readonly FileFormat<Menu, Menu> Format = new(
        FormatPolicy.For("menu", "2.1"),
        "menuFormatVersion",
        (menu, _) => menu,
        (menu, problems) => problems.Distinct(menu.Dishes.Select(dish => dish.Name), "dishes", "name"));

    [Fact]
    public void AGoodFileIsReadWithItsCommentsAndItsKindInAnyPlace()
    {
        var menu = Format.Parse(
            """
            {
              // A person wrote this.
              "menuFormatVersion": "2.0",
              "title": "Lunch",
              "dishes": [
                { "name": "Leek", "kind": "soup", "heat": "hot" },
                { "kind": "bread", "name": "Rye", "slices": 2, },
              ],
            }
            """,
            "lunch.json").OrThrow();

        Assert.Equal("Lunch", menu.Title);
        Assert.Equal([new Dish.Soup("Leek", Heat.Hot), new Dish.Bread("Rye", 2)], menu.Dishes);
    }

    [Fact]
    public void EveryProblemWithTheShapeIsReportedAtOnce()
    {
        var refused = Refused("""
            {
              "menuFormatVersion": "2.1",
              "titel": "Lunch",
              "note": null,
              "dishes": [
                { "kind": "soup", "name": " ", "heat": "tepid", "slices": 2 },
                { "kind": "stew", "name": "Beef" },
                { "name": "Plain" },
                { "kind": "bread", "name": null, "slices": "two" },
                null
              ]
            }
            """);

        Assert.Equal(
            [
                "titel is not a known member; the members are title, dishes, note",
                "dishes[0].name is blank",
                "dishes[0].heat is \"tepid\", but must be one of cold, hot, luke-warm",
                "dishes[0].slices is not a known member; the members are heat, name",
                "dishes[1].kind is \"stew\", but must be one of soup, bread",
                "dishes[2].kind is missing, but must be one of soup, bread",
                "dishes[3].name is null",
                "dishes[3].slices is \"two\", but must be a whole number",
                "dishes[4] is null",
                "title is missing",
            ],
            refused);
    }

    [Fact]
    public void AFormatsOwnRulesAreAskedOnceTheShapeIsRight()
    {
        Assert.Equal(
            ["dishes[2].name repeats 'Rye' from dishes[0]"],
            Refused("""
                {
                  "menuFormatVersion": "2.1",
                  "title": "Lunch",
                  "dishes": [
                    { "kind": "bread", "name": "Rye", "slices": 1 },
                    { "kind": "bread", "name": "Oat", "slices": 1 },
                    { "kind": "bread", "name": "Rye", "slices": 1 }
                  ]
                }
                """));
    }

    [Fact]
    public void ARuleThatHoldsAddsNothingAndOneThatDoesNotIsReportedWhereItIsAbout()
    {
        var format = new FileFormat<Menu, Menu>(
            FormatPolicy.For("menu", "2.1"),
            "menuFormatVersion",
            (menu, _) => menu,
            (menu, problems) =>
            {
                problems.AddUnless(menu.Title.Length > 0, "title", "is empty");
                problems.AddUnless(menu.Dishes.Count > 1, "dishes", "offers no choice");
            });

        var refused = Assert.IsType<FileReading<Menu>.Refused>(format.Parse(
            """{ "menuFormatVersion": "2.1", "title": "Lunch", "dishes": [{ "kind": "bread", "name": "Rye", "slices": 2 }] }""", "lunch.json"));

        Assert.Equal($"'lunch.json' cannot be used as a menu:{Environment.NewLine}  - dishes offers no choice", refused.Message);
    }

    [Theory]
    [InlineData("{ not json", "is not valid JSON")]
    [InlineData("[]", "cannot be used as a menu: the root is not a JSON object")]
    [InlineData("""{ "title": "Lunch" }""", "does not state 'menuFormatVersion'")]
    [InlineData("""{ "menuFormatVersion": "3.0", "anything": 1 }""", "version '3.0'")]
    [InlineData("""{ "menuFormatVersion": "2.1", "title": "a", "title": "b", "dishes": [] }""", "is not valid JSON")]
    public void AFileThatIsNotOneOfTheseIsRefusedBeforeItsMembersAreJudged(string text, string said)
    {
        var refused = Assert.IsType<FileReading<Menu>.Refused>(Format.Parse(text, "lunch.json"));

        Assert.Contains(said, refused.Message, StringComparison.Ordinal);
        Assert.Contains("lunch.json", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AFileWhoseMistakeIsABugCanThrowWhatARefusalSays()
    {
        var reading = Format.Parse("[]", "lunch.json");

        var thrown = Assert.Throws<InvalidDataException>(() => reading.OrThrow());

        Assert.Equal(Assert.IsType<FileReading<Menu>.Refused>(reading).Message, thrown.Message);
    }

    [Fact]
    public void AValueWithItsOwnConverterIsReadByIt()
    {
        var format = new FileFormat<Order, Order>(FormatPolicy.For("order", "1.0"), "version", (order, _) => order);

        var order = format.Parse("""{ "version": "1.0", "amount": { "cents": 250 }, "size": { "kind": 2, "grams": 1.5 }, "note": { "any": [1] } }""", "order.json").OrThrow();

        Assert.Equal(new Amount(250), order.Amount);
        Assert.Equal(new Size.Weight(1.5m), order.Size);
        Assert.Equal(JsonValueKind.Object, order.Note.ValueKind);
    }

    [Fact]
    public void AnAmountItsConverterRefusesAndAStructWithAMissingPartAreReported()
    {
        var format = new FileFormat<Order, Order>(FormatPolicy.For("order", "1.0"), "version", (order, _) => order);

        var refused = Assert.IsType<FileReading<Order>.Refused>(format.Parse(
            """{ "version": "1.0", "amount": 2, "size": { "kind": 3 }, "at": { "x": 1 }, "note": 1 }""", "order.json"));

        Assert.Contains("amount is 2, but must be a value of the type Amount", refused.Message, StringComparison.Ordinal);
        Assert.Contains("size.kind is 3, but must be one of 2", refused.Message, StringComparison.Ordinal);
        Assert.Contains("at.y is missing", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEnumsValueIsNamedAsAFileWritesIt()
    {
        Assert.Equal("hot", FileWord.Of(Heat.Hot));
        Assert.Equal("luke-warm", FileWord.Of(Heat.Tepid));
    }

    private static IEnumerable<string> Refused(string text) =>
        Assert.IsType<FileReading<Menu>.Refused>(Format.Parse(text, "lunch.json")).Message
            .Split("  - ")
            .Skip(1)
            .Select(problem => problem.Trim());

    internal enum Heat
    {
        Cold,
        Hot,

        [JsonStringEnumMemberName("luke-warm")]
        Tepid,
    }

    internal sealed record Order
    {
        public required Amount Amount { get; init; }

        public required Size Size { get; init; }

        public required JsonElement Note { get; init; }

        public Place? At { get; init; }
    }

    internal readonly record struct Place(int X, int Y);

    [JsonConverter(typeof(AmountConverter))]
    internal sealed record Amount(int Cents);

    [JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
    [JsonDerivedType(typeof(Weight), 2)]
    internal abstract record Size
    {
        internal sealed record Weight(decimal Grams) : Size;
    }

    internal sealed class AmountConverter : JsonConverter<Amount>
    {
        public override Amount Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            new(JsonElement.ParseValue(ref reader).GetProperty("cents").GetInt32());

        public override void Write(Utf8JsonWriter writer, Amount value, JsonSerializerOptions options) => throw new NotSupportedException();
    }

    internal sealed record Menu
    {
        public required string Title { get; init; }

        public required IReadOnlyList<Dish> Dishes { get; init; }

        public string? Note { get; init; }

        public int Count => Dishes.Count;
    }

    [JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
    [JsonDerivedType(typeof(Soup), "soup")]
    [JsonDerivedType(typeof(Bread), "bread")]
    internal abstract record Dish(string Name)
    {
        internal sealed record Soup(string Name, Heat Heat) : Dish(Name);

        internal sealed record Bread(string Name, int Slices) : Dish(Name);
    }
}

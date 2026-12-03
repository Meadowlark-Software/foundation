namespace Meadowlark.Foundation.Architecture.Tests;

public sealed class TypeShapeCheckTests
{
    private const string TwoMethods = """
        namespace Shapes;

        public sealed class Busy
        {
            public void First() { }

            public void Second() { }
        }
        """;

    private const string TwoDependencies = """
        namespace Shapes;

        public sealed class Needy
        {
            public Needy(int first, int second) { }
        }

        public sealed record Data(int First, int Second);
        """;

    private const string LongMethod = """
        namespace Shapes;

        public sealed class Long
        {
            public int Run()
            {
                var total = 0;
                total++;
                return total;
            }
        }
        """;

    private static readonly TypeShapeLimits Tight = new() { MaxMethods = 1, MaxConstructorParameters = 1, MaxMethodLines = 3 };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ATypeWithTooManyMethodsIsAViolation()
    {
        var result = await RunAsync(TwoMethods);

        Assert.Equal("Shapes.Busy has 2 methods; the limit is 1", Assert.Single(result.Violations).Message);
    }

    [Fact]
    public async Task AConstructorWithTooManyParametersIsAViolationButARecordsAreNot()
    {
        var result = await RunAsync(TwoDependencies);

        Assert.Equal(["Shapes.Needy", "Shapes.Data"], result.Inspected);
        Assert.Equal("Shapes.Needy", Assert.Single(result.Violations).Subject);
    }

    [Fact]
    public async Task ALongMethodIsAViolationAtItsLine()
    {
        var result = await RunAsync(LongMethod);

        var violation = Assert.Single(result.Violations);
        Assert.Equal("src/Shape.cs:5", violation.Location);
        Assert.Contains("6-line method", violation.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FilesUnderBuildOutputAreNotRead()
    {
        var repository = await new InMemoryRepository().WithFileAsync("src/obj/Generated.cs", TwoMethods);

        var result = await new TypeShapeCheck(repository.Sources("src"), Tight, []).RunAsync(Token);

        Assert.Empty(result.Inspected);
    }

    private static async Task<CheckResult> RunAsync(string source)
    {
        var repository = await new InMemoryRepository().WithFileAsync("src/Shape.cs", source);
        return await new TypeShapeCheck(repository.Sources("src"), Tight, []).RunAsync(Token);
    }
}

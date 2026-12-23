using Meadowlark.Foundation.Build.CodeFixes;
using Microsoft.CodeAnalysis.CodeFixes;

namespace Meadowlark.Foundation.Build.Analyzers.Tests;

public sealed class PrimaryConstructorCodeFixProviderTests
{
    private static readonly PrimaryConstructorAnalyzer Analyzer = new();
    private static readonly PrimaryConstructorCodeFixProvider Provider = new();

    private const string Clock = "public interface IClock { int Now(); }\n";

    [Fact]
    public async Task AParameterAMemberUsesBecomesAPrivateReadonlyField()
    {
        const string Source = Clock + """
            public sealed class Timer(IClock clock)
            {
                public int Read() => clock.Now();
            }
            """;

        Assert.Equal(Clock + """
            public sealed class Timer
            {
                private readonly IClock _clock;

                public Timer(IClock clock)
                {
                    _clock = clock;
                }

                public int Read() => _clock.Now();
            }
            """, await CodeFix.FixedAsync(Analyzer, Provider, Source));
    }

    [Fact]
    public async Task AnInitializerThatReadsAParameterMovesIntoTheConstructor()
    {
        const string Source = """
            public sealed class Window(int size)
            {
                private readonly int[] _cells = new int[size];
                public int Count => _cells.Length;
            }
            """;

        Assert.Equal("""
            public sealed class Window
            {
                private readonly int[] _cells;

                public Window(int size)
                {
                    _cells = new int[size];
                }

                public int Count => _cells.Length;
            }
            """, await CodeFix.FixedAsync(Analyzer, Provider, Source));
    }

    [Fact]
    public async Task AFieldInitializedWithAParameterAsItIsStandsForItAndAPropertyInitializerMoves()
    {
        const string Source = Clock + """
            public sealed class Timer(IClock clock)
            {
                private readonly IClock _source = clock;
                public IClock Clock { get; } = clock;
                public int Read() => clock.Now() + _source.Now();
            }
            """;

        Assert.Equal(Clock + """
            public sealed class Timer
            {
                private readonly IClock _source;

                public Timer(IClock clock)
                {
                    _source = clock;
                    Clock = clock;
                }

                public IClock Clock { get; }
                public int Read() => _source.Now() + _source.Now();
            }
            """, await CodeFix.FixedAsync(Analyzer, Provider, Source));
    }

    [Fact]
    public async Task AParameterSomethingAssignsBecomesAWritableFieldAndAnAbstractClassesConstructorIsProtected()
    {
        const string Source = """
            public abstract class Counter(int start)
            {
                public int Next() => start++;
            }
            """;

        Assert.Equal("""
            public abstract class Counter
            {
                private int _start;

                protected Counter(int start)
                {
                    _start = start;
                }

                public int Next() => _start++;
            }
            """, await CodeFix.FixedAsync(Analyzer, Provider, Source));
    }

    [Fact]
    public async Task ArgumentsToTheBaseStayItsArguments()
    {
        const string Animal = "public class Animal { public Animal(string name) { Name = name; } public string Name { get; } }\n";
        const string Source = Animal + """
            public sealed class Dog(string name, int age) : Animal(name)
            {
                public int Age() => age;
            }
            """;

        Assert.Equal(Animal + """
            public sealed class Dog : Animal
            {
                private readonly int _age;

                public Dog(string name, int age) : base(name)
                {
                    _age = age;
                }

                public int Age() => _age;
            }
            """, await CodeFix.FixedAsync(Analyzer, Provider, Source));
    }

    [Fact]
    public async Task TheClassesParameterDocsMoveToTheConstructor()
    {
        const string Source = Clock + """
            /// <summary>Reads the time.</summary>
            /// <param name="clock">The clock it reads.</param>
            public sealed class Timer(IClock clock)
            {
                public int Read() => clock.Now();
            }
            """;

        Assert.Equal(Clock + """
            /// <summary>Reads the time.</summary>
            public sealed class Timer
            {
                private readonly IClock _clock;

                /// <summary>Initializes a new instance of the <see cref="Timer"/> class.</summary>
                /// <param name="clock">The clock it reads.</param>
                public Timer(IClock clock)
                {
                    _clock = clock;
                }

                public int Read() => _clock.Now();
            }
            """, await CodeFix.FixedAsync(Analyzer, Provider, Source));
    }

    [Fact]
    public async Task EveryPartOfAPartialClassUsesTheField()
    {
        const string First = Clock + """
            public sealed partial class Timer(IClock clock)
            {
                public int Read() => clock.Now();
            }
            """;
        const string Second = """
            public sealed partial class Timer
            {
                public int Twice() => clock.Now() * 2;
            }
            """;

        var texts = await CodeFix.FixedAsync(Analyzer, Provider, [First, Second]);

        Assert.Contains("private readonly IClock _clock;", texts[0], StringComparison.Ordinal);
        Assert.Contains("public int Read() => _clock.Now();", texts[0], StringComparison.Ordinal);
        Assert.Contains("public int Twice() => _clock.Now() * 2;", texts[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANameAParameterGaveATupleElementOrAnAnonymousTypesMemberIsKept()
    {
        const string Source = """
            public sealed class Pairs(int left, int right)
            {
                public object Anonymous() => new { left, right };
                public int Total() { var pair = (left, right); return pair.left + pair.right; }
                public (int A, int B) Named() => (left, right);
                public string Which() => nameof(left);
            }
            """;

        var fixedText = await CodeFix.FixedAsync(Analyzer, Provider, Source);

        Assert.Contains("new { left = _left, right = _right }", fixedText, StringComparison.Ordinal);
        Assert.Contains("var pair = (left: _left, right: _right);", fixedText, StringComparison.Ordinal);
        Assert.Contains("public (int A, int B) Named() => (_left, _right);", fixedText, StringComparison.Ordinal);
        Assert.Contains("public string Which() => \"left\";", fixedText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FixingAllInADocumentConvertsEveryClass()
    {
        const string Source = Clock + """
            public sealed class Timer(IClock clock)
            {
                public int Read() => clock.Now();
            }

            public sealed class Alarm(IClock clock, int at)
            {
                public bool Due() => clock.Now() >= at;
            }
            """;

        var fixedText = Assert.Single(await CodeFix.FixedAllAsync(Analyzer, Provider, FixAllScope.Document, [Source]));

        Assert.Contains("public Timer(IClock clock)", fixedText, StringComparison.Ordinal);
        Assert.Contains("public bool Due() => _clock.Now() >= _at;", fixedText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AClassWhoseFieldNameIsTakenIsNotFixed()
    {
        const string Source = Clock + """
            public sealed class Timer(IClock clock)
            {
                private readonly int _clock = 3;
                public int Read() => clock.Now() + _clock;
            }
            """;

        Assert.Empty(await CodeFix.ActionsAsync(Analyzer, Provider, Source));
    }
}

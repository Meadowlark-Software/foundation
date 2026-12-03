using System.Reflection;

namespace MeadowlarkLabs.Foundation.Build.Tests;

public sealed class BannedSymbolsTests
{
    private const string BannedSymbols = "BannedSymbols.txt";

    private static readonly Assembly[] SearchedAssemblies =
    [
        typeof(object).Assembly,
        Assembly.Load(new AssemblyName("System.Console")),
        Assembly.Load(new AssemblyName("System.ComponentModel.TypeConverter")),
    ];

    [Fact]
    public void EveryBannedSymbolNamesAnApiThatExists()
    {
        var ids = ReadDocumentationIds();

        Assert.NotEmpty(ids);
        Assert.All(ids, id => Assert.True(Exists(id), $"'{id}' names no API in the runtime."));
    }

    [Theory]
    [InlineData("P:System.DateTime.UtcNow")]
    [InlineData("P:System.DateTimeOffset.UtcNow")]
    [InlineData("T:System.Diagnostics.Stopwatch")]
    [InlineData("M:System.Threading.Tasks.Task.Delay(System.TimeSpan)")]
    [InlineData("T:System.IO.File")]
    [InlineData("T:System.IO.Directory")]
    [InlineData("T:System.Console")]
    [InlineData("P:System.Random.Shared")]
    [InlineData("M:System.Environment.GetEnvironmentVariable(System.String)")]
    public void EachAmbientSourceTheRulesNameIsBanned(string id)
    {
        Assert.Contains(id, ReadDocumentationIds());
    }

    [Fact]
    public void EnvironmentNewLineStaysAllowed()
    {
        var ids = ReadDocumentationIds();

        Assert.Contains(ids, id => id.StartsWith("P:System.Environment.", StringComparison.Ordinal));
        Assert.DoesNotContain("T:System.Environment", ids);
        Assert.DoesNotContain("P:System.Environment.NewLine", ids);
    }

    private static List<string> ReadDocumentationIds() =>
        [.. PackageFile.ReadLines(BannedSymbols).Select(line => line.Split(';')[0])];

    private static bool Exists(string id)
    {
        var kind = id[0];
        var body = id[2..];
        if (kind == 'T')
        {
            return ResolveType(body) is not null;
        }

        var parenthesis = body.IndexOf('(', StringComparison.Ordinal);
        var path = parenthesis < 0 ? body : body[..parenthesis];
        var dot = path.LastIndexOf('.', StringComparison.Ordinal);
        var type = ResolveType(path[..dot]);
        var name = path[(dot + 1)..];
        if (type is null)
        {
            return false;
        }

        if (kind == 'P')
        {
            return type.GetProperty(name, BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance) is not null;
        }

        var parameterNames = parenthesis < 0 ? [] : body[(parenthesis + 1)..^1].Split(',');
        var parameterTypes = parameterNames.Select(ResolveType).ToArray();
        if (parameterTypes.Any(parameter => parameter is null))
        {
            return false;
        }

        var types = parameterTypes.Select(parameter => parameter!).ToArray();
        return name == "#ctor"
            ? type.GetConstructor(types) is not null
            : type.GetMethod(name, BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance, types) is not null;
    }

    private static Type? ResolveType(string documentationName)
    {
        // Documentation IDs separate nested types with '.', where reflection uses '+'.
        var name = documentationName;
        while (true)
        {
            var found = SearchedAssemblies.Select(assembly => assembly.GetType(name)).FirstOrDefault(type => type is not null);
            if (found is not null)
            {
                return found;
            }

            var dot = name.LastIndexOf('.', StringComparison.Ordinal);
            if (dot < 0)
            {
                return null;
            }

            name = string.Concat(name.AsSpan(0, dot), "+", name.AsSpan(dot + 1));
        }
    }
}

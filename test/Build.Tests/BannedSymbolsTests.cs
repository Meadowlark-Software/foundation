using System.Reflection;

namespace Meadowlark.Foundation.Build.Tests;

public sealed class BannedSymbolsTests
{
    private const string BannedSymbols = "BannedSymbols.txt";

    private const string FileBans = "BannedSymbols.Files.txt";

    private static readonly Assembly[] SearchedAssemblies =
    [
        typeof(object).Assembly,
        Assembly.Load(new AssemblyName("System.Console")),
        Assembly.Load(new AssemblyName("System.ComponentModel.TypeConverter")),
        Assembly.Load(new AssemblyName("System.Diagnostics.Process")),
    ];

    [Fact]
    public void EveryBannedSymbolNamesAnApiThatExists()
    {
        var ids = ReadDocumentationIds();

        Assert.NotEmpty(ids);
        Assert.All(ids, id => Assert.True(Exists(id), $"'{id}' does not name an API in the runtime."));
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
    [InlineData("M:System.Random.#ctor")]
    [InlineData("M:System.IO.FileStream.#ctor(System.String,System.IO.FileMode)")]
    [InlineData("M:System.IO.FileStream.#ctor(System.String,System.IO.FileStreamOptions)")]
    [InlineData("M:System.IO.Path.GetTempPath")]
    [InlineData("M:System.IO.Path.GetTempFileName")]
    [InlineData("M:System.IO.Path.GetFullPath(System.String)")]
    [InlineData("T:System.Diagnostics.Process")]
    public void EachAmbientSourceTheRulesNameIsBanned(string id)
    {
        Assert.Contains(id, ReadDocumentationIds());
    }

    // The messages once sent everyone to IEnvironment, even for values it does not have.
    [Fact]
    public void AMessageThatNamesIEnvironmentNamesAMemberItHas()
    {
        const string Seam = " of an injected IEnvironment";
        List<string> api = [.. PackageFile.ReadLines("Platform.PublicAPI.Shipped.txt"), .. PackageFile.ReadLines("Platform.PublicAPI.Unshipped.txt")];
        var messages = PackageFile.ReadLines(BannedSymbols).Select(line => line.Split(';')[1])
            .Where(message => message.Contains("injected IEnvironment", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(messages);
        Assert.All(messages, message =>
        {
            Assert.EndsWith(Seam, message, StringComparison.Ordinal);
            var member = $"Meadowlark.Foundation.Platform.IEnvironment.{message[..^Seam.Length].Split(' ')[^1]}";
            Assert.Contains(api, line => line.StartsWith($"{member}(", StringComparison.Ordinal) || line.StartsWith($"{member}.get", StringComparison.Ordinal));
        });
    }

    [Fact]
    public void EnvironmentNewLineStaysAllowed()
    {
        var ids = ReadDocumentationIds();

        Assert.Contains(ids, id => id.StartsWith("P:System.Environment.", StringComparison.Ordinal));
        Assert.DoesNotContain("T:System.Environment", ids);
        Assert.DoesNotContain("P:System.Environment.NewLine", ids);
    }

    [Fact]
    public void EveryFileStreamConstructorThatTakesAPathIsBanned()
    {
        var ids = ReadDocumentationIds();
        var constructors = typeof(FileStream).GetConstructors()
            .Where(constructor => constructor.GetParameters().FirstOrDefault()?.ParameterType == typeof(string))
            .Select(constructor => $"M:System.IO.FileStream.#ctor({string.Join(',', constructor.GetParameters().Select(p => p.ParameterType.FullName))})")
            .ToList();

        Assert.NotEmpty(constructors);
        Assert.All(constructors, id => Assert.Contains(id, ids));
    }

    [Theory]
    [InlineData("M:System.Random.#ctor(System.Int32)")]
    [InlineData("M:System.IO.Path.GetFullPath(System.String,System.String)")]
    [InlineData("M:System.IO.FileStream.#ctor(Microsoft.Win32.SafeHandles.SafeFileHandle,System.IO.FileAccess)")]
    public void PureOverloadsOfBannedMembersStayAllowed(string id)
    {
        Assert.True(Exists(id), $"'{id}' does not name an API in the runtime.");
        Assert.DoesNotContain(id, ReadDocumentationIds());
    }

    [Fact]
    public void OnlyFileSystemApisAreInTheListTestsSkip()
    {
        var ids = ReadDocumentationIds(FileBans);

        Assert.Contains("T:System.IO.File", ids);
        Assert.All(ids, id => Assert.True(
            id.StartsWith("T:System.IO.", StringComparison.Ordinal)
                || id.StartsWith("M:System.IO.FileStream.#ctor(", StringComparison.Ordinal)
                || id.StartsWith("M:System.IO.Path.GetTemp", StringComparison.Ordinal),
            $"'{id}' is not a file system API. Move it to {BannedSymbols}."));
        Assert.Empty(ids.Intersect(ReadDocumentationIds(BannedSymbols)));
    }

    [Fact]
    public void TheFileSystemListIsLeftOutOfTestsAndLibrariesOnlyTestsUse()
    {
        using var stream = typeof(BannedSymbolsTests).Assembly.GetManifestResourceStream("Meadowlark.Foundation.Build.props")
            ?? throw new InvalidOperationException("There is no embedded package file named 'Meadowlark.Foundation.Build.props'.");
        var lists = System.Xml.Linq.XDocument.Load(stream).Descendants("AdditionalFiles")
            .ToDictionary(
                item => ((string?)item.Attribute("Include") ?? string.Empty).Replace("$(MSBuildThisFileDirectory)", string.Empty, StringComparison.Ordinal),
                item => (string?)item.Attribute("Condition"));

        Assert.Null(lists[BannedSymbols]);
        Assert.Equal("'$(IsTestProject)' != 'true' and '$(IsTestSupportProject)' != 'true'", lists[FileBans]);
    }

    private static List<string> ReadDocumentationIds() => [.. ReadDocumentationIds(BannedSymbols), .. ReadDocumentationIds(FileBans)];

    private static List<string> ReadDocumentationIds(string name) =>
        [.. PackageFile.ReadLines(name).Select(line => line.Split(';')[0])];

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
        var types = parameterNames.Select(ResolveType).OfType<Type>().ToArray();
        if (types.Length != parameterNames.Length)
        {
            return false;
        }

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

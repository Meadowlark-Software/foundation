using System.Text.Json;
using System.Text.Json.Nodes;

namespace Meadowlark.Foundation.Platform.Configuration;

/// <summary>One kind of JSON configuration file a person writes: its version, its shape, its own rules and what it becomes.</summary>
/// <typeparam name="TFile">The shape of the file, whose members say what is required and of what type.</typeparam>
/// <typeparam name="T">What the rest of the program uses.</typeparam>
/// <remarks>
/// <para>
/// .NET's configuration binder ignores a member it does not know, so a misspelled setting keeps its default without a
/// word. Here the whole shape is checked before anything is built, and every problem is reported together: an unknown,
/// missing, null, blank or mistyped member anywhere in the file, then the rules only this kind of file has. Comments and
/// trailing commas are allowed, and an enum is written by its camelCase name.
/// </para>
/// <para>
/// The version member is not one of <typeparamref name="TFile"/>'s: it is read first, since another version's members may
/// mean other things. A format has no services, so a static property may hold it.
/// </para>
/// </remarks>
public sealed class ConfigFormat<TFile, T> : IConfigFormat<T>
    where TFile : class
{
    private readonly FormatPolicy _policy;
    private readonly string _versionMember;
    private readonly Func<TFile, string, T> _build;
    private readonly Action<TFile, ConfigProblems>? _rules;

    /// <summary>Describes one kind of file.</summary>
    /// <param name="policy">What the file is called, and the versions this build reads.</param>
    /// <param name="versionMember">The member that states its version, such as <c>formatVersion</c>.</param>
    /// <param name="build">Turns a file with nothing wrong into what the program uses, given where it came from.</param>
    /// <param name="rules">The rules the shape cannot say, or <c>null</c> for none.</param>
    public ConfigFormat(
        FormatPolicy policy,
        string versionMember,
        Func<TFile, string, T> build,
        Action<TFile, ConfigProblems>? rules = null)
    {
        _policy = policy;
        _versionMember = versionMember;
        _build = build;
        _rules = rules;
    }

    /// <inheritdoc />
    public T Parse(string text, string source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        var document = Document(text, source);
        var problems = new ConfigProblems();

        ConfigShape.Check(document, typeof(TFile), ConfigJson.Options, problems);
        problems.ThrowIfAny(source, _policy.Name);

        TFile file;

        try
        {
            file = document.Deserialize<TFile>(ConfigJson.Options)!; // A document with no shape problem is an object.
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"'{source}' cannot be used as a {_policy.Name}: {exception.Message}", exception);
        }

        _rules?.Invoke(file, problems);
        problems.ThrowIfAny(source, _policy.Name);

        return _build(file, source);
    }

    /// <summary>The document without its version, which is checked first: another version's members mean other things.</summary>
    private JsonObject Document(string text, string source)
    {
        JsonNode? read;

        try
        {
            read = JsonNode.Parse(text, documentOptions: new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
                AllowDuplicateProperties = false,
            });
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"'{source}' is not JSON: {exception.Message}", exception);
        }

        if (read is not JsonObject document)
        {
            throw new InvalidDataException($"'{source}' holds no {_policy.Name}.");
        }

        if (document[_versionMember] is not JsonValue stated || !stated.TryGetValue<string>(out var version) || string.IsNullOrWhiteSpace(version))
        {
            throw new InvalidDataException($"'{source}' states no '{_versionMember}', and this build reads {_policy.Name} {_policy.CurrentVersion}.");
        }

        _policy.EnsureSupported(source, version);
        document.Remove(_versionMember);

        return document;
    }
}

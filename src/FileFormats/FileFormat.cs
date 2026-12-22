using System.Text.Json;
using System.Text.Json.Nodes;

namespace Meadowlark.Foundation.FileFormats;

/// <summary>Represents a versioned JSON file format that a person writes, read strictly.</summary>
/// <typeparam name="TFile">The type the JSON is deserialized to, whose members define what is required and of what type.</typeparam>
/// <typeparam name="T">The type the file is built into.</typeparam>
/// <remarks>
/// <para>
/// The whole file is checked before anything is built. Every unknown, missing, null, blank, or mistyped member is
/// reported together. If there are none, the format's own rules run, and every problem they add is reported together.
/// </para>
/// <para>
/// Comments and trailing commas are allowed. Members and enum values are written by their camelCase names.
/// </para>
/// <para>
/// A <see langword="required"/> member of <typeparamref name="TFile"/>, or a constructor parameter with no default, must
/// be present, and only a nullable member can be <see langword="null"/>.
/// </para>
/// <para>
/// The version member is checked first and is not a member of <typeparamref name="TFile"/>. A format has no
/// dependencies, so a static property can hold it.
/// </para>
/// </remarks>
public sealed class FileFormat<TFile, T> : IFileFormat<T>
    where TFile : class
{
    private readonly FormatPolicy _policy;
    private readonly string _versionMember;
    private readonly Func<TFile, string, T> _build;
    private readonly Action<TFile, FileProblems>? _rules;

    /// <summary>Initializes a new instance of the <see cref="FileFormat{TFile, T}"/> class.</summary>
    /// <param name="policy">The format's name and the versions this build reads.</param>
    /// <param name="versionMember">The name of the member that states the file's version, such as <c>formatVersion</c>.</param>
    /// <param name="build">A function that builds the result from a valid file and its source.</param>
    /// <param name="rules">
    /// An action that adds problems the type cannot express, run only if the file's shape is valid, or
    /// <see langword="null"/> for none.
    /// </param>
    public FileFormat(
        FormatPolicy policy,
        string versionMember,
        Func<TFile, string, T> build,
        Action<TFile, FileProblems>? rules = null)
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
        var problems = new FileProblems();

        FileShape.Check(document, typeof(TFile), FileJson.Options, problems);
        problems.ThrowIfAny(source, _policy.Name);

        TFile file;

        try
        {
            file = document.Deserialize<TFile>(FileJson.Options)!; // A document with no shape problem is an object.
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"'{source}' cannot be used as a {_policy.Name}: {exception.Message}", exception);
        }

        _rules?.Invoke(file, problems);
        problems.ThrowIfAny(source, _policy.Name);

        return _build(file, source);
    }

    /// <summary>Parses the document, checks its version, and returns it without the version member.</summary>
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
            throw new InvalidDataException($"'{source}' is not valid JSON: {exception.Message}", exception);
        }

        if (read is not JsonObject document)
        {
            throw new InvalidDataException($"'{source}' cannot be used as a {_policy.Name}: the root is not a JSON object.");
        }

        if (document[_versionMember] is not JsonValue stated || !stated.TryGetValue<string>(out var version) || string.IsNullOrWhiteSpace(version))
        {
            throw new InvalidDataException(
                $"'{source}' does not state '{_versionMember}' as text. This build reads {_policy.Name} version '{_policy.CurrentVersion}'.");
        }

        _policy.EnsureSupported(source, version);
        document.Remove(_versionMember);

        return document;
    }
}

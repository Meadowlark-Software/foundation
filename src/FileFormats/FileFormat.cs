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
    /// <exception cref="ArgumentException"><paramref name="source"/> is blank.</exception>
    public FileReading<T> Parse(string text, string source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        JsonNode? document;

        try
        {
            document = JsonNode.Parse(text, documentOptions: new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
                AllowDuplicateProperties = false,
            });
        }
        catch (JsonException exception)
        {
            return new FileReading<T>.Refused($"'{source}' is not valid JSON: {exception.Message}");
        }

        return document is JsonObject members
            ? ReadVersion(members, source)
            : new FileReading<T>.Refused($"'{source}' cannot be used as a {_policy.Name}: the root is not a JSON object.");
    }

    /// <summary>Checks the version, then reads the other members.</summary>
    private FileReading<T> ReadVersion(JsonObject document, string source)
    {
        if (document[_versionMember] is not JsonValue stated || !stated.TryGetValue<string>(out var version) || string.IsNullOrWhiteSpace(version))
        {
            return new FileReading<T>.Refused(
                $"'{source}' does not state '{_versionMember}' as text. This build reads {_policy.Name} version '{_policy.CurrentVersion}'.");
        }

        if (!_policy.IsSupported(version))
        {
            return new FileReading<T>.Refused(_policy.Unsupported(source, version));
        }

        document.Remove(_versionMember);
        return ReadMembers(document, source);
    }

    private FileReading<T> ReadMembers(JsonObject document, string source)
    {
        var problems = new FileProblems();
        FileShape.Check(document, typeof(TFile), FileJson.Options, problems);

        if (problems.Any)
        {
            return new FileReading<T>.Refused(problems.Describe(source, _policy.Name));
        }

        TFile file;

        try
        {
            file = document.Deserialize<TFile>(FileJson.Options)!; // A document with no shape problem is an object.
        }
        catch (JsonException exception)
        {
            return new FileReading<T>.Refused($"'{source}' cannot be used as a {_policy.Name}: {exception.Message}");
        }

        _rules?.Invoke(file, problems);

        return problems.Any
            ? new FileReading<T>.Refused(problems.Describe(source, _policy.Name))
            : new FileReading<T>.Read(_build(file, source));
    }
}

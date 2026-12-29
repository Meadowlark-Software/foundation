namespace Meadowlark.Foundation.FileFormats;

/// <summary>Represents the versions of a file format that this build writes and reads.</summary>
/// <remarks>
/// A file states its version as <c>major.minor</c>. A change that gives a member another meaning raises the major
/// version, and a reader rejects a major version it does not know.
/// </remarks>
public sealed class FormatPolicy
{
    private FormatPolicy(string name, string currentVersion, IReadOnlyList<string> readableMajors)
    {
        Name = name;
        CurrentVersion = currentVersion;
        ReadableMajors = readableMajors;
    }

    /// <summary>Gets the format's display name, such as <c>"price list"</c>.</summary>
    public string Name { get; }

    /// <summary>Gets the version this build writes, such as <c>"2.1"</c>.</summary>
    public string CurrentVersion { get; }

    /// <summary>Gets the major versions this build reads, starting with the current one.</summary>
    public IReadOnlyList<string> ReadableMajors { get; }

    /// <summary>Creates a policy that reads the current major version and the listed older ones.</summary>
    /// <param name="name">The format's display name.</param>
    /// <param name="currentVersion">The version this build writes.</param>
    /// <param name="olderMajors">The older major versions this build still reads, such as <c>"1"</c>.</param>
    /// <returns>The policy.</returns>
    /// <exception cref="ArgumentException"><paramref name="name"/>, <paramref name="currentVersion"/>, or a listed major version is blank.</exception>
    public static FormatPolicy For(string name, string currentVersion, params IReadOnlyList<string> olderMajors)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        foreach (var major in olderMajors)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(major, nameof(olderMajors));
        }

        return new FormatPolicy(name, currentVersion, [.. olderMajors.Prepend(MajorOf(currentVersion)).Distinct(StringComparer.Ordinal)]);
    }

    /// <summary>Gets the major part of a version.</summary>
    /// <param name="version">The version, such as <c>"1.4"</c> or <c>"12"</c>.</param>
    /// <returns>The major version, such as <c>"1"</c> or <c>"12"</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="version"/> is blank.</exception>
    public static string MajorOf(string version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        return version.Split('.', 2)[0];
    }

    /// <summary>Determines whether this build reads a file of the specified version.</summary>
    /// <param name="version">The version the file states.</param>
    /// <returns>
    /// <see langword="true"/> if the major version is readable; otherwise, <see langword="false"/>, including for a blank
    /// version.
    /// </returns>
    public bool IsSupported(string? version) =>
        !string.IsNullOrWhiteSpace(version) && ReadableMajors.Contains(MajorOf(version), StringComparer.Ordinal);

    /// <summary>Throws if this build does not read the specified version.</summary>
    /// <param name="source">The source of the version, such as the file's path, used in the error message.</param>
    /// <param name="version">The version the file states.</param>
    /// <exception cref="ArgumentException"><paramref name="source"/> or <paramref name="version"/> is blank.</exception>
    /// <exception cref="InvalidDataException">This build does not read <paramref name="version"/>.</exception>
    public void EnsureSupported(string source, string? version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        if (!IsSupported(version))
        {
            throw new InvalidDataException(Unsupported(source, version));
        }
    }

    /// <summary>Describes a version that this build does not read, and the versions it does.</summary>
    internal string Unsupported(string source, string version) =>
        $"'{source}' states {Name} version '{version}', but this build reads {string.Join(" or ", ReadableMajors.Select(major => $"'{major}.x'"))} "
        + $"and writes '{CurrentVersion}'.";
}

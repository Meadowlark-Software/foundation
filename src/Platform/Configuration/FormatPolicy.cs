namespace Meadowlark.Foundation.Platform.Configuration;

/// <summary>What the reader of one file format accepts: its name, the version this build writes, and the major versions it reads.</summary>
/// <remarks>
/// A file states its version as <c>major.minor</c>. A change that gives a member another meaning raises the major, and a
/// reader refuses a major it does not know rather than read the file as something it is not.
/// </remarks>
public sealed class FormatPolicy
{
    private FormatPolicy(string name, string currentVersion, IReadOnlyList<string> readableMajors)
    {
        Name = name;
        CurrentVersion = currentVersion;
        ReadableMajors = readableMajors;
    }

    /// <summary>The format as a person names it, such as <c>"price list"</c>.</summary>
    public string Name { get; }

    /// <summary>The version this build writes, such as <c>"2.1"</c>.</summary>
    public string CurrentVersion { get; }

    /// <summary>The major versions this build reads, its own first.</summary>
    public IReadOnlyList<string> ReadableMajors { get; }

    /// <summary>A policy that reads the current major and those listed.</summary>
    /// <param name="name">The format as a person names it.</param>
    /// <param name="currentVersion">The version this build writes.</param>
    /// <param name="olderMajors">The majors besides the current one that this build still reads, such as <c>"1"</c>.</param>
    /// <exception cref="ArgumentException">The name, the version or a listed major is blank.</exception>
    public static FormatPolicy For(string name, string currentVersion, params IReadOnlyList<string> olderMajors)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        foreach (var major in olderMajors)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(major, nameof(olderMajors));
        }

        return new FormatPolicy(name, currentVersion, [.. olderMajors.Prepend(MajorOf(currentVersion)).Distinct(StringComparer.Ordinal)]);
    }

    /// <summary>The major part of a version: <c>"1"</c> for <c>"1.4"</c>, and <c>"12"</c> for <c>"12"</c>.</summary>
    /// <param name="version">The version.</param>
    /// <exception cref="ArgumentException">The version is blank.</exception>
    public static string MajorOf(string version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        return version.Split('.', 2)[0];
    }

    /// <summary>Whether this build reads a file that states <paramref name="version"/>.</summary>
    /// <param name="version">The version the file states; a blank one is not supported.</param>
    public bool IsSupported(string? version) =>
        !string.IsNullOrWhiteSpace(version) && ReadableMajors.Contains(MajorOf(version), StringComparer.Ordinal);

    /// <summary>Refuses a version this build does not read.</summary>
    /// <param name="source">What states the version, such as the file's path, for the message.</param>
    /// <param name="version">The version it states.</param>
    /// <exception cref="ArgumentException">The source or the version is blank.</exception>
    /// <exception cref="InvalidDataException">This build does not read the version; the message names both.</exception>
    public void EnsureSupported(string source, string? version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        if (!IsSupported(version))
        {
            throw new InvalidDataException(
                $"'{source}' states {Name} version '{version}', and this build reads {string.Join(" or ", ReadableMajors.Select(major => $"'{major}.x'"))} "
                + $"(it writes '{CurrentVersion}').");
        }
    }
}

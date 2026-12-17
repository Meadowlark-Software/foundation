// This type and PhysicalFileManipulation are the only places the banned file APIs are allowed: they are the file system
// everything else injects.
#pragma warning disable RS0030

namespace Meadowlark.Foundation.Platform;

/// <summary>Provides directory operations on the machine's file system.</summary>
internal sealed class PhysicalDirectoryManipulation : IDirectoryManipulation
{
    public bool Exists(string path) => Directory.Exists(path);

    public void Create(string path) => Directory.CreateDirectory(path);

    public void Delete(string path, bool recursive) => Directory.Delete(path, recursive);

    public IReadOnlyList<string> EnumerateFiles(string path, string pattern) =>
        Sorted(Directory.GetFiles(Path.GetFullPath(path), pattern, Options(recursive: false)));

    public IReadOnlyList<string> EnumerateFilesRecursively(string path, string pattern) =>
        Sorted(Directory.GetFiles(Path.GetFullPath(path), pattern, Options(recursive: true)));

    public IReadOnlyList<string> EnumerateDirectories(string path) =>
        Sorted(Directory.GetDirectories(Path.GetFullPath(path), "*", Options(recursive: false)));

    public string? GetParent(string path) => Directory.GetParent(path)?.FullName;

    // Simple matching makes * and ? mean the same on every platform, without Win32's three-letter extension quirk. By
    // default, EnumerationOptions leaves out hidden and system entries without a word.
    private static EnumerationOptions Options(bool recursive) => new()
    {
        MatchType = MatchType.Simple,
        RecurseSubdirectories = recursive,
        IgnoreInaccessible = false,
        AttributesToSkip = FileAttributes.None,
    };

    private static string[] Sorted(string[] paths)
    {
        Array.Sort(paths, StringComparer.Ordinal);
        return paths;
    }
}

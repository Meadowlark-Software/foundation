// Only this type and PhysicalFileManipulation may use the banned file APIs, because everything else injects them.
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

    // Simple matching makes * and ? match the same way on every platform, without Win32's special case for three-letter
    // extensions. By default, EnumerationOptions skips hidden and system entries.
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

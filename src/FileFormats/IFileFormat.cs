namespace Meadowlark.Foundation.FileFormats;

/// <summary>Defines a reader for one kind of file that a person writes.</summary>
/// <typeparam name="T">The type the file is read as.</typeparam>
public interface IFileFormat<out T>
{
    /// <summary>Parses a file's text.</summary>
    /// <param name="text">The file's text.</param>
    /// <param name="source">The source of the text, such as the file's path, used in error messages.</param>
    /// <returns>The value the file describes.</returns>
    /// <exception cref="InvalidDataException">The file is invalid; the message lists every problem.</exception>
    T Parse(string text, string source);
}

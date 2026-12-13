namespace Meadowlark.Foundation.Platform.Configuration;

/// <summary>Reads one kind of configuration file that a person writes.</summary>
/// <typeparam name="T">What the file becomes.</typeparam>
public interface IConfigFormat<out T>
{
    /// <summary>Reads a whole file.</summary>
    /// <param name="text">The file's text.</param>
    /// <param name="source">Where the text came from, such as the file's path, for the message.</param>
    /// <exception cref="InvalidDataException">The file cannot be used; the message lists everything wrong with it.</exception>
    T Parse(string text, string source);
}

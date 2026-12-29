namespace Meadowlark.Foundation.FileFormats;

/// <summary>Represents the outcome of reading one file that a person writes.</summary>
/// <typeparam name="T">The type the file is read as.</typeparam>
public closed record FileReading<T>
{
    /// <summary>Gets the value the file describes, for a file whose mistake is a bug, such as one the application ships.</summary>
    /// <returns>The value.</returns>
    /// <exception cref="InvalidDataException">The file was refused; the message is <see cref="Refused.Message"/>.</exception>
    public T OrThrow() => this switch
    {
        Read read => read.Value,
        Refused refused => throw new InvalidDataException(refused.Message),
    };

    /// <summary>Represents a valid file.</summary>
    /// <param name="Value">The value the file describes.</param>
    public sealed record Read(T Value) : FileReading<T>;

    /// <summary>Represents a file that cannot be used.</summary>
    /// <param name="Message">A message for the person who wrote the file, which names the file and lists every problem.</param>
    public sealed record Refused(string Message) : FileReading<T>;
}

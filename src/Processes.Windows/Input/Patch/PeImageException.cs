namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Represents the error that occurs when a module's bytes are not a PE image this library can read or patch.</summary>
/// <remarks>The message names the value found and the value expected.</remarks>
public sealed class PeImageException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="PeImageException"/> class with a specified error message.</summary>
    /// <param name="message">The message that describes the error.</param>
    public PeImageException(string message)
        : base(message)
    {
    }
}

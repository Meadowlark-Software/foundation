namespace Meadowlark.Foundation.Processes.Input;

/// <summary>Provides a method that parses the name of an <see cref="InputTransport"/>.</summary>
public static class InputTransportSpelling
{
    /// <summary>
    /// Converts <c>patched</c>, <c>injected</c>, or <c>posted</c> to an <see cref="InputTransport"/>, ignoring case and
    /// surrounding whitespace.
    /// </summary>
    /// <param name="text">The text to convert.</param>
    /// <param name="transport">
    /// When this method returns, the transport <paramref name="text"/> names, or <see cref="InputTransport.Patched"/> if it
    /// names none.
    /// </param>
    /// <returns><see langword="true"/> if <paramref name="text"/> names a transport; otherwise, <see langword="false"/>.</returns>
    /// <remarks>Do not use <paramref name="transport"/> as a default when this method returns <see langword="false"/>.</remarks>
    public static bool TryParse(string text, out InputTransport transport)
    {
        switch (text.Trim().ToLowerInvariant())
        {
            case "patched":
                transport = InputTransport.Patched;

                return true;
            case "injected":
                transport = InputTransport.Injected;

                return true;
            case "posted":
                transport = InputTransport.Posted;

                return true;
            default:
                transport = InputTransport.Patched;

                return false;
        }
    }
}

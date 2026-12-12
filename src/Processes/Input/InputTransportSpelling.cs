namespace Meadowlark.Foundation.Processes.Input;

/// <summary>The words a user types for an <see cref="InputTransport"/>.</summary>
public static class InputTransportSpelling
{
    /// <summary>Reads <c>patched</c>, <c>injected</c> or <c>posted</c>, in any case and with surrounding whitespace.</summary>
    /// <param name="text">What the user typed.</param>
    /// <param name="transport">The transport the word denotes, or <see cref="InputTransport.Patched"/> when it denotes none.</param>
    /// <returns>Whether the word denotes a transport.</returns>
    /// <remarks>Refused rather than defaulted, so a session never runs on a mechanism nobody asked for.</remarks>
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

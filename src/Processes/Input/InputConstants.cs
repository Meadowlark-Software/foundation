namespace Meadowlark.Foundation.Processes.Input;

/// <summary>
/// The numbers the input mechanism is tuned by.
/// </summary>
public static class InputConstants
{
    /// <summary>
    /// How long inputs stay down by default.
    /// </summary>
    /// <remarks>
    /// Long enough for a program that polls its input 25 times a second, short enough not to read as a drag.
    /// </remarks>
    public static readonly TimeSpan DefaultHold = TimeSpan.FromMilliseconds(40);
}

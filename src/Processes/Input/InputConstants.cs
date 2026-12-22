namespace Meadowlark.Foundation.Processes.Input;

/// <summary>Provides the default timings of input.</summary>
public static class InputConstants
{
    /// <summary>Represents the default time a key or button is held down, 40 milliseconds.</summary>
    /// <remarks>
    /// It is long enough for a program that polls its input 25 times a second to see, and short enough not to count as a
    /// drag.
    /// </remarks>
    public static readonly TimeSpan DefaultHold = TimeSpan.FromMilliseconds(40);
}

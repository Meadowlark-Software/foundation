namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>A module's bytes are not a PE image whose export directory can be read.</summary>
/// <remarks>
/// Refused with the actual and expected value rather than parsed optimistically: a wrong <c>e_lfanew</c>
/// or a 32-bit magic produces a "resolved" address that points into the middle of something else, which a patch
/// would then write into.
/// </remarks>
public sealed class PeImageException : Exception
{
    /// <summary>An image that could not be read as one, and why.</summary>
    public PeImageException(string message)
        : base(message)
    {
    }
}

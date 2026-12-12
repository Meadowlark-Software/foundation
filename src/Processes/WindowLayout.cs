namespace Meadowlark.Foundation.Processes;

/// <summary>
/// Geometry of the located window and its client area, in virtual-screen
/// coordinates.
/// </summary>
/// <remarks>
/// The client origin is needed for input; getting it wrong offsets every click by the border and title bar.
/// </remarks>
public sealed record WindowLayout(
    int WindowLeft,
    int WindowTop,
    int WindowWidth,
    int WindowHeight,
    int ClientLeft,
    int ClientTop,
    int ClientWidth,
    int ClientHeight)
{
    /// <summary>
    /// Whether <paramref name="client"/> lies inside the client area.
    /// </summary>
    /// <param name="client">A point in client-area pixels, with the client origin at <c>(0,0)</c>.</param>
    /// <remarks>
    /// Half-open: a point at <c>ClientWidth</c> lands on the frame, not in the client area.
    /// </remarks>
    public bool ContainsClient(DiscretePoint client) =>
        client.X >= 0 && client.Y >= 0 && client.X < ClientWidth && client.Y < ClientHeight;

    /// <summary>The layout in words, for a diagnostic.</summary>
    public string Describe() =>
        $"window={WindowWidth}x{WindowHeight} at ({WindowLeft},{WindowTop}) " +
        $"client={ClientWidth}x{ClientHeight} at ({ClientLeft},{ClientTop})";
}

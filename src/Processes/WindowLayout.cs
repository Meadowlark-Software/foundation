namespace Meadowlark.Foundation.Processes;

/// <summary>Represents the bounds of a window and its client area, in virtual-screen pixels.</summary>
/// <param name="WindowLeft">The window's left edge.</param>
/// <param name="WindowTop">The window's top edge.</param>
/// <param name="WindowWidth">The window's width, including its frame.</param>
/// <param name="WindowHeight">The window's height, including its frame.</param>
/// <param name="ClientLeft">The client area's left edge.</param>
/// <param name="ClientTop">The client area's top edge.</param>
/// <param name="ClientWidth">The client area's width.</param>
/// <param name="ClientHeight">The client area's height.</param>
/// <remarks>
/// Convert client-area points to screen points from <see cref="ClientLeft"/> and <see cref="ClientTop"/>, not the
/// window's edges, or every click is offset by the frame and title bar.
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
    /// <summary>Determines whether a point is inside the client area.</summary>
    /// <param name="client">A point in client-area pixels, with the client area's origin at <c>(0,0)</c>.</param>
    /// <returns>
    /// <see langword="true"/> if <paramref name="client"/> is inside the client area; otherwise, <see langword="false"/>. A
    /// point at <see cref="ClientWidth"/> or <see cref="ClientHeight"/> is outside it.
    /// </returns>
    public bool ContainsClient(DiscretePoint client) =>
        client.X >= 0 && client.Y >= 0 && client.X < ClientWidth && client.Y < ClientHeight;

    /// <summary>Describes the layout, for a diagnostic.</summary>
    /// <returns>The layout, such as <c>window=800x600 at (0,0) client=784x561 at (8,31)</c>.</returns>
    public string Describe() =>
        $"window={WindowWidth}x{WindowHeight} at ({WindowLeft},{WindowTop}) " +
        $"client={ClientWidth}x{ClientHeight} at ({ClientLeft},{ClientTop})";
}

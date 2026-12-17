namespace Meadowlark.Foundation.Processes.Input;

/// <summary>Provides methods that move and read the operating system's cursor.</summary>
/// <remarks>
/// An injected absolute move enters the input stream, while <c>SetCursorPos</c> generates no event, so a program that
/// tracks input events keeps its own last-known position. Read <see cref="Position"/> from the same mover that moved the
/// cursor.
/// </remarks>
public interface ICursorMover
{
    /// <summary>Gets the cursor's position, as the operating system reports it, in virtual-screen pixels.</summary>
    DiscretePoint Position { get; }

    /// <summary>Moves the cursor.</summary>
    /// <param name="screen">The position to move the cursor to, in virtual-screen pixels.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    ValueTask MoveTo(DiscretePoint screen);
}

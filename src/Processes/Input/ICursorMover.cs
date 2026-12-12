namespace Meadowlark.Foundation.Processes.Input;

/// <summary>
/// Moves the one cursor the OS has, which is the only thing the input mechanisms disagree about.
/// </summary>
/// <remarks>
/// <para>
/// An injected absolute move enters the input stream; <c>SetCursorPos</c> generates no event, so a program that tracks
/// input events keeps its own last-known position.
/// </para>
/// <para>
/// Not a second <see cref="IPointer"/>, which would make the mechanism a silent last-registration-wins choice.
/// <see cref="Position"/> is here because the read-back must come from the mechanism that moved the cursor.
/// </para>
/// </remarks>
public interface ICursorMover
{
    /// <summary>The cursor's position, as the OS reports it, in virtual-screen pixels.</summary>
    DiscretePoint Position { get; }

    /// <summary>Moves the cursor to <paramref name="screen"/>, in virtual-screen pixels.</summary>
    ValueTask MoveTo(DiscretePoint screen);
}

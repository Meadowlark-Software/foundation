namespace Meadowlark.Foundation.Actors.Testing;

/// <summary>A save the test kit had fail. The actor goes back to its saved state and goes on, whatever its supervision says.</summary>
public sealed class SimulatedFailureException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="SimulatedFailureException"/> class.</summary>
    public SimulatedFailureException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SimulatedFailureException"/> class.</summary>
    /// <param name="message">What failed.</param>
    public SimulatedFailureException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SimulatedFailureException"/> class.</summary>
    /// <param name="message">What failed.</param>
    /// <param name="innerException">What caused it.</param>
    public SimulatedFailureException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

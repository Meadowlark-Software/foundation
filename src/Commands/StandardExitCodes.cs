namespace Meadowlark.Foundation.Commands;

/// <summary>Provides the exit codes every command shares.</summary>
/// <remarks>A tool can define more codes for its own commands' results.</remarks>
public static class StandardExitCodes
{
    /// <summary>The command succeeded.</summary>
    public const int Ok = 0;

    /// <summary>The environment cannot support the command, such as a missing process, an unreadable file, or an unexpected failure.</summary>
    public const int EnvironmentProblem = 1;

    /// <summary>The command line is invalid; the conventional <c>EX_USAGE</c> value.</summary>
    public const int Usage = 64;
}

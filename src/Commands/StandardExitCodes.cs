namespace Meadowlark.Foundation.Commands;

/// <summary>The exit codes every command shares; a tool adds its own for its commands' other answers.</summary>
public static class StandardExitCodes
{
    /// <summary>The command did what it was asked.</summary>
    public const int Ok = 0;

    /// <summary>The environment cannot support the command: a missing process, an unreadable file, an unexpected failure.</summary>
    public const int EnvironmentProblem = 1;

    /// <summary>Bad usage, the conventional <c>EX_USAGE</c> value.</summary>
    public const int Usage = 64;
}

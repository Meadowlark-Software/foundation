namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>What a desk does with a question.</summary>
public enum Way
{
    Reply,
    Throw,
    ReplyThenThrow,
    Keep,
    KeepThenThrow,

    /// <summary>Waits for the test, then stops the desk.</summary>
    WaitThenStop,
}

public sealed record Question(Way Way) : IRequest<string>;

/// <summary>Has another desk answer, then throws if asked to.</summary>
public sealed record PassTo(string Other, Way Way, bool ThenThrow) : IRequest<string>;

/// <summary>Answers the questions kept, then throws if asked to.</summary>
public sealed record AnswerKept(bool ThenThrow);

[WireProtocol<string>("desks")]
public union DeskMessage(Question, PassTo, AnswerKept);

public sealed record DeskState(int Questions);

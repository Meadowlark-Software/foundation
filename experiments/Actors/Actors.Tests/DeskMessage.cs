namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>What a desk does with a question.</summary>
public enum Way
{
    Reply,
    Throw,
    ReplyThenThrow,
    Keep,
    KeepThenThrow,

    /// <summary>Waits for the test, then has the desk stopped.</summary>
    WaitThenStop,
}

public sealed record Question(Way Way) : IRequest<string>;

/// <summary>Has another desk answer, then throws if asked to.</summary>
public sealed record PassTo(string Other, Way Way, bool ThenThrow) : IRequest<string>;

/// <summary>Asks another desk beside the messages and replies with what it says, though the handler throws if asked to.</summary>
public sealed record Relay(string Other, Way Way, bool ThenThrow) : IRequest<string>;

/// <summary>Answers the questions kept, from work beside the messages or at once, then throws if asked to.</summary>
public sealed record AnswerKept(bool Beside, bool ThenThrow);

[WireProtocol<string>("desks")]
public union DeskMessage(Question, PassTo, Relay, AnswerKept);

public sealed record DeskState(int Questions);

using Microsoft.CodeAnalysis;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>The rules the actor generator and analyzers report.</summary>
/// <remarks>Static: a lookup table of immutable descriptors.</remarks>
internal static class ActorDiagnostics
{
    public static readonly DiagnosticDescriptor MissingHandler = new(
        "ACT001",
        "A case of the protocol has no handler",
        "The actor has no Handle method for {0}, a case of its protocol",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NotACase = new(
        "ACT002",
        "A handler takes a type that is not a case",
        "Handle takes {0}, which is not a case of the actor's protocol",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor CannotGenerate = new(
        "ACT003",
        "The class cannot have its Receive generated",
        "An actor {0}",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor BadHandler = new(
        "ACT004",
        "A handler's signature is wrong or repeated",
        "{0}",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor CannotCross = new(
        "ACT005",
        "A wire protocol cannot cross between processes",
        "{0}",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor CannotSave = new(
        "ACT006",
        "An actor's state cannot be saved",
        "{0}",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnsafeTell = new(
        "ACT007",
        "An actor that keeps its state tells another by the short form",
        "'{0}' can be lost, and is sent even if this actor's state is then not saved; use the context's Send, or Tell if that is fine",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor Unsaved = new(
        "ACT008",
        "An actor that keeps its state can change something that is not saved",
        "'{0}' can change but is not saved, so it is lost when the actor stops or fails; {1}, or mark it [NotSaved]",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor SharedWithWork = new(
        "ACT009",
        "Work beside an actor uses what its handlers may be changing",
        "'{0}' is used by work that runs at the same time as the actor's handlers; copy what it needs to a local first, and change the actor when its result comes",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor Unreadable = new(
        "ACT010",
        "What was saved or sent before could not be read",
        "{0}",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NotRecorded = new(
        "ACT011",
        "The recorded shapes are not up to date",
        "ActorShapes.txt does not match this project's saved states and messages; build it on your own machine, which updates the file, and commit that",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor Waiting = new(
        "ACT012",
        "An actor waits for another",
        "'{0}' holds up this actor until another is ready, and both stall if that one waits for this; call it in work given to the context's Run, forward the request, or mark the method [MayWait] if the other never waits for this actor",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor Overwritten = new(
        "ACT013",
        "A change to an actor's state is overwritten",
        "'{0}' changes State, but this assignment read State before calling it, so it overwrites that change; call it first, in a statement of its own",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ChangingQuestion = new(
        "ACT014",
        "The handler of a question does more than read",
        "{0} is an IQuestion, which promises its asker that nothing changes, but its handler {1}; make it an IRequest, or mark a cache [NotSaved]",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor RiskyAsk = new(
        "ACT015",
        "An actor that keeps its state asks another to change",
        "What '{0}' does to the other actor stands even if this one then fails or is not saved; use the context's Send, or if the other only reads, make its message an IQuestion",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor LostReply = new(
        "ACT016",
        "Nothing handles the reply to a request an actor sends",
        "{0} is sent, but nothing handles its reply; declare 'void HandleReply({0} request, {1} reply)', empty if the reply does not matter",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor LostWork = new(
        "ACT017",
        "Work that an actor's state waits for is lost by a crash",
        "This handler saves a change and {0}",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor BadReader = new(
        "ACT018",
        "An actor cannot be given events, or does what a projection must not",
        "{0}",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor BadPublisher = new(
        "ACT019",
        "An actor publishes events that are not its own",
        "{0}",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor ChangedProjection = new(
        "ACT020",
        "A projection works out its state in another way than before",
        "'{0}' was changed, which applies only to events from now on, and leaves what it worked out before as it was; to have all of it worked out again, serve it under another name too, with its kind's As; then, or if it comes out the same, delete this line",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor Lagging = new(
        "ACT021",
        "An actor that keeps its state goes by an answer that may be old",
        "The answer of {0} lags behind {1}, so what this actor does by it may be wrong by now; ask the actor that publishes them, or mark the method [MayLag] if an old answer does no harm",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor Unawaited = new(
        "ACT022",
        "An actor starts something that nobody waits for",
        "{0}; await it, or give it to the context's Run",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor IgnoredOutcome = new(
        "ACT023",
        "What became of a message or a wait is ignored",
        "This {0} is ignored, but nothing else says that it failed or took too long; {1}, or write '_ =' before it if that does not matter",
        "Actors",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>Finds a rule the generator reports from a model; the others are reported where they are found.</summary>
    public static DiagnosticDescriptor ById(string id) => id switch
    {
        "ACT001" => MissingHandler,
        "ACT002" => NotACase,
        "ACT003" => CannotGenerate,
        "ACT004" => BadHandler,
        "ACT005" => CannotCross,
        "ACT006" => CannotSave,
        "ACT018" => BadReader,
        "ACT019" => BadPublisher,
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, "Expected ACT001 to ACT006, ACT018, or ACT019."),
    };
}

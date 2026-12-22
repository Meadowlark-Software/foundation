using Microsoft.CodeAnalysis;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>The rules the actor generator reports.</summary>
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
        "Handle {0}",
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

    public static DiagnosticDescriptor ById(string id) => id switch
    {
        "ACT001" => MissingHandler,
        "ACT002" => NotACase,
        "ACT003" => CannotGenerate,
        "ACT004" => BadHandler,
        "ACT005" => CannotCross,
        "ACT006" => CannotSave,
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, "Expected ACT001 to ACT006."),
    };
}
